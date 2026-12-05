using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal sealed record ForegroundImportedSegment(long BackupRecordId, long ResultRecordId);
internal sealed record ForegroundImportOutput(string DatabasePath, string Sha256, IReadOnlyList<ForegroundImportedSegment> Imported);

internal static class CurrentFirstForegroundStaging
{
    // Build accepts only closed copies. Its output must not replace an active database.
    public static ForegroundImportOutput Build(string backupSnapshot, string currentSnapshot, string outputPath,
        CurrentFirstForegroundPreview approvedPreview, ForegroundOverlapPolicy policy)
    {
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        var binding = approvedPreview.Binding ?? throw new InvalidOperationException("Import requires a preview tied to the input snapshots.");
        backupSnapshot = KeepLaterStagingBuilder.CheckSnapshot(backupSnapshot);
        currentSnapshot = KeepLaterStagingBuilder.CheckSnapshot(currentSnapshot);
        if (!Path.IsPathFullyQualified(outputPath) || !string.Equals(Path.GetExtension(outputPath), ".db", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose an absolute .db output path.", nameof(outputPath));
        outputPath = Path.GetFullPath(outputPath);
        CheckNewOutput(outputPath);
        using var backupLease = new FileStream(backupSnapshot, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var currentLease = new FileStream(currentSnapshot, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (KeepLaterStagingBuilder.Hash(backupSnapshot) != binding.BackupHash || KeepLaterStagingBuilder.Hash(currentSnapshot) != binding.CurrentHash)
            throw new InvalidOperationException("Import snapshots changed; review the preview again.");
        KeepLaterStagingBuilder.ValidateSnapshot(backupSnapshot);
        KeepLaterStagingBuilder.ValidateSnapshot(currentSnapshot);
        var preview = CurrentFirstForegroundPreview.Read(backupSnapshot, currentSnapshot, binding.ObservedAt,
            includeIdle: approvedPreview.IdleRows is not null, period: binding.Period);
        if (preview.IdleAnalysisUnavailable || approvedPreview.IdleAnalysisUnavailable)
            throw new InvalidDataException("Idle activity could not be verified.");
        var selected = Select(preview, policy);

        var parent = Path.GetDirectoryName(outputPath)!;
        Directory.CreateDirectory(parent);
        var staging = Path.Combine(parent, $"ActiveLogbook-import-staging-{Guid.NewGuid():N}.db");
        var owned = false;
        try
        {
            using (var copy = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                currentLease.CopyTo(copy);
            }
            IReadOnlyList<ForegroundImportedSegment> receipt = [];
            if (selected.Length != 0)
            {
                using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
                    { DataSource = staging, Mode = SqliteOpenMode.ReadWrite, Pooling = false, ForeignKeys = true }.ToString());
                connection.Open();
                using (var pragma = connection.CreateCommand())
                {
                    pragma.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA journal_mode=DELETE;";
                    pragma.ExecuteNonQuery();
                }
                using var transaction = connection.BeginTransaction();
                receipt = Append(connection, transaction, selected);
                transaction.Commit();
            }
            KeepLaterStagingBuilder.ValidateSnapshot(staging);
            KeepLaterStagingBuilder.CheckSnapshot(backupSnapshot);
            KeepLaterStagingBuilder.CheckSnapshot(currentSnapshot);
            CheckNewOutput(outputPath);
            var hash = KeepLaterStagingBuilder.Hash(staging);
            File.Move(staging, outputPath, overwrite: false);
            return new(outputPath, hash, receipt);
        }
        finally
        {
            if (owned)
                foreach (var suffix in new[] { "", "-journal", "-wal", "-shm" })
                    try { File.Delete(staging + suffix); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static (ForegroundImportPayload Payload, ForegroundImportRow Plan)[] Select(
        CurrentFirstForegroundPreview preview, ForegroundOverlapPolicy policy)
    {
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        return preview.Rows.Select(row => (row.Payload, Plan: policy == ForegroundOverlapPolicy.KeepSameAppEdges ? row.WithEdges : row.Default))
            .Where(row => row.Plan.Segments.Count != 0).Select(row =>
                (row.Payload ?? throw new InvalidDataException("An import candidate has no resolved app."), row.Plan)).ToArray();
    }

    internal static IReadOnlyList<ForegroundImportedSegment> Append(SqliteConnection connection, SqliteTransaction transaction,
        (ForegroundImportPayload Payload, ForegroundImportRow Plan)[] selected, IReadOnlyDictionary<long, long>? newApps = null)
    {
        var receipt = new List<ForegroundImportedSegment>();
        if (selected.Length == 0) return receipt.AsReadOnly();
        TimePilotStorage.EnsureForegroundEndUnconfirmedColumn(connection, transaction);
        newApps ??= CreateMissingApps(connection, transaction, AppSegments(selected));
        foreach (var (payload, plan) in selected)
        {
            var appId = payload.CurrentAppId ?? newApps[payload.BackupAppId];
            foreach (var segment in plan.Segments)
            {
                var clipped = plan.Decision == ForegroundImportDecision.AddEdges;
                var duration = plan.Decision == ForegroundImportDecision.AddObservation ? 0
                    : clipped ? CurrentFirstForegroundPreview.ElapsedMs(segment.Start, segment.End) : payload.DurationMs;
                var last = payload.LastObservation;
                if (clipped && last is { } value)
                    last = value < segment.Start ? null : (value > segment.End ? segment.End : value);
                receipt.Add(new(plan.BackupId, InsertRecord(connection, transaction, appId, segment, duration, last, payload.EndUnconfirmed)));
            }
        }
        return receipt.AsReadOnly();
    }

    internal static IEnumerable<(ForegroundImportPayload App, ForegroundImportSegment Segment)> AppSegments(
        IEnumerable<(ForegroundImportPayload Payload, ForegroundImportRow Plan)> selected) =>
        selected.SelectMany(row => row.Plan.Segments.Select(segment => (row.Payload, segment)));

    internal static IReadOnlyDictionary<long, long> CreateMissingApps(SqliteConnection connection, SqliteTransaction transaction,
        IEnumerable<(ForegroundImportPayload App, ForegroundImportSegment Segment)> rows)
    {
        var categories = new Dictionary<ImportedAppCategory, long>();
        var now = Format(DateTimeOffset.UtcNow);
        return rows.Where(row => row.App.CurrentAppId is null).GroupBy(row => row.App.BackupAppId).ToDictionary(group => group.Key, group =>
        {
            var app = group.First().App;
            long? categoryId = null;
            if (app.Category is { } category)
            {
                categoryId = category.CurrentId;
                if (categoryId is null)
                {
                    if (!categories.TryGetValue(category, out var added))
                    {
                        added = CurrentFirstImportCategories.Insert(connection, transaction, category, now);
                        categories.Add(category, added);
                    }
                    categoryId = added;
                }
            }
            return InsertApp(connection, transaction, app, group.Min(row => row.Segment.Start),
                group.Max(row => row.Segment.End), categoryId, now);
        });
    }

    private static void CheckNewOutput(string path)
    {
        KeepLaterStagingBuilder.CheckReparsePoints(path);
        if (Path.Exists(path)) throw new IOException("Import output must be a new file.");
        KeepLaterStagingBuilder.CheckSidecars(path);
    }

    private static long InsertApp(SqliteConnection connection, SqliteTransaction transaction, ForegroundImportPayload app,
        DateTimeOffset first, DateTimeOffset last, long? categoryId, string now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO apps(process_name,display_name,executable_path,first_seen_at,last_seen_at,
                primary_category_id,primary_category_source,primary_category_updated_at)
            VALUES($process,$display,$path,$first,$last,$category,$source,$updated) RETURNING id;
            """;
        command.Parameters.AddWithValue("$process", app.Process);
        command.Parameters.AddWithValue("$display", app.Display);
        command.Parameters.AddWithValue("$path", (object?)app.Path ?? DBNull.Value);
        command.Parameters.AddWithValue("$first", Format(first));
        command.Parameters.AddWithValue("$last", Format(last));
        command.Parameters.AddWithValue("$category", (object?)categoryId ?? DBNull.Value);
        command.Parameters.AddWithValue("$source", categoryId is null ? AppCategorySource.None : AppCategorySource.Import);
        command.Parameters.AddWithValue("$updated", categoryId is null ? DBNull.Value : now);
        return (long)command.ExecuteScalar()!;
    }

    private static long InsertRecord(SqliteConnection connection, SqliteTransaction transaction, long appId,
        ForegroundImportSegment segment, long? duration, DateTimeOffset? last, bool endUnconfirmed)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO foreground_sessions(app_id,started_at,ended_at,duration_ms,last_observed_at,end_unconfirmed)
            VALUES($id,$start,$end,$duration,$last,$endUnconfirmed) RETURNING id;
            """;
        command.Parameters.AddWithValue("$id", appId);
        command.Parameters.AddWithValue("$start", Format(segment.Start));
        command.Parameters.AddWithValue("$end", Format(segment.End));
        command.Parameters.AddWithValue("$duration", (object?)duration ?? DBNull.Value);
        command.Parameters.AddWithValue("$last", last is { } value ? Format(value) : DBNull.Value);
        command.Parameters.AddWithValue("$endUnconfirmed", endUnconfirmed ? 1 : 0);
        return (long)command.ExecuteScalar()!;
    }

    internal static string Format(DateTimeOffset time) => time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
}
