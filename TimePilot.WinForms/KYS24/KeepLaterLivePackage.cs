using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal enum KeepLaterBuildStage { CheckSnapshots, AnalyzeRecords, BuildResult, CreateSafetyBackup }

internal sealed record RestoreSessionReview(bool FromBackup, string Table, long Id,
    DateTimeOffset Start, DateTimeOffset? End, DateTimeOffset? Last,
    DateTimeOffset? RetainedStart, DateTimeOffset? RetainedEnd, bool Blocked);
internal sealed record KeepLaterNormalizedEvidence(IReadOnlyList<RestoreSessionReview> Sessions, int Adjusted, int Omitted, KeepLaterRestorePreview Preview);

internal sealed record RestoreBackupAppOption(long Id, string Name, string? Path, string? Category, long? ReservedFor);
internal sealed record RestoreAppReview(long Id, string Name, string? BackupPath, string? CurrentPath,
    RestoreMappingAction Action, bool HasRetainedActivity, bool CanResolvePath, long? DefaultTarget, RestoreBackupAppOption? ExplicitTarget);

internal sealed record KeepLaterLivePackage(string DirectoryPath, string ResultPath, string ResultHash,
    string SourceHash, string SettingsHash, string SafetyPath, string SafetyHash, KeepLaterRestorePreparation Preparation, int AdjustedSessions, int OmittedBackupRecords)
{
    public const string BoundaryPolicy = "keep-later-observed-clipping-v2";
    internal IReadOnlyList<RestoreSessionReview> SessionReview { get; init; } = [];
    internal IReadOnlyList<RestoreAppReview> AppReview { get; init; } = [];
    internal IReadOnlyList<RestoreBackupAppOption> BackupAppOptions { get; init; } = [];

    public static KeepLaterLivePackage Create(KeepLaterPreparationCapture capture, string sourceHash, string parent,
        IReadOnlyDictionary<long, long>? appTargets = null, IProgress<KeepLaterBuildStage>? progress = null,
        bool analysisOnly = false)
    {
        if (capture.ReferenceAt is not { } cutoff || cutoff > capture.ObservedAt)
            throw new InvalidDataException("A valid backup metadata cutoff is required.");
        progress?.Report(KeepLaterBuildStage.CheckSnapshots);
        var root = analysisOnly ? capture.LiveWorkingDirectory : Path.Combine(parent, "keep-later-" + Guid.NewGuid().ToString("N"));
        KeepLaterStagingBuilder.CheckReparsePoints(root);
        Directory.CreateDirectory(root);
        using (var settings = JsonDocument.Parse(File.ReadAllBytes(capture.SettingsSnapshot)))
            if (settings.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Invalid current settings.");
        var safety = Path.Combine(root, "before-restore.zip");
        var backup = Path.Combine(root, "normalized-backup.db");
        var current = Path.Combine(root, "normalized-current.db");
        var evidence = analysisOnly ? capture.NormalizedEvidence : null;
        if (evidence is null)
        {
            File.Copy(capture.BackupSnapshot, backup);
            File.Copy(capture.CurrentSnapshot, current);
            KeepLaterStagingBuilder.ValidateSnapshot(backup);
            KeepLaterStagingBuilder.ValidateSnapshot(current);
            progress?.Report(KeepLaterBuildStage.AnalyzeRecords);
            var sessions = new List<RestoreSessionReview>();
            var adjusted = Normalize(backup, cutoff, capture.ObservedAt, before: true, sessions, out var omitted)
                + Normalize(current, cutoff, capture.ObservedAt, before: false, sessions, out _);
            using var b = Open(backup);
            using var c = Open(current);
            evidence = new(sessions.AsReadOnly(), adjusted, omitted, KeepLaterRestorePreviewReader.Read(b, c, cutoff, capture.ObservedAt));
            if (analysisOnly) capture.NormalizedEvidence = evidence;
        }
        else progress?.Report(KeepLaterBuildStage.AnalyzeRecords);
        KeepLaterRestorePreparation plan;
        RestoreAppReview[] appReview;
        RestoreBackupAppOption[] options;
        using (var b = Open(backup))
        using (var c = Open(current))
        {
            var backupState = CategoryImportService.ReadState(b);
            var currentState = CategoryImportService.ReadState(c);
            var retainedApps = KeepLaterStagingBuilder.ReadRetainedCurrentApps(c, cutoff);
            plan = KeepLaterRestorePreparation.Build(evidence.Preview, backupState, currentState,
                HashShared(backup), HashShared(current), RestoreSettingsChoice.KeepCurrent,
                retainedCurrentApps: retainedApps, appTargets: appTargets);
            var backupByName = backupState.Apps.ToDictionary(a => a.Process, StringComparer.OrdinalIgnoreCase);
            var currentByName = currentState.Apps.ToDictionary(a => a.Process, StringComparer.OrdinalIgnoreCase);
            var currentById = currentState.Apps.ToDictionary(a => a.Id);
            var categoriesById = backupState.Categories.ToDictionary(c => c.Id, c => c.Name);
            options = backupState.Apps.Select(a => new RestoreBackupAppOption(a.Id, a.Process, a.Path,
                a.CategoryId is { } categoryId ? categoriesById.GetValueOrDefault(categoryId) : null,
                currentByName.GetValueOrDefault(a.Process)?.Id)).ToArray();
            var optionsById = options.ToDictionary(a => a.Id);
            appReview = plan.Apps.Select(mapping =>
            {
                var currentApp = currentById[mapping.CurrentId];
                var backupApp = backupByName.GetValueOrDefault(currentApp.Process);
                var pathDiffers = KeepLaterRestorePreparation.PathsConflict(backupApp?.Path, currentApp.Path);
                var chosen = plan.AppTargets.TryGetValue(currentApp.Id, out var targetId) ? optionsById[targetId] : null;
                var retained = retainedApps.Contains(currentApp.Id);
                return new RestoreAppReview(currentApp.Id, currentApp.Process, chosen is null ? backupApp?.Path : chosen.Path, currentApp.Path, mapping.Action,
                    retained, pathDiffers && retained, backupApp?.Id, chosen);
            }).ToArray();
        }
        File.WriteAllText(Path.Combine(root, "policy.json"), JsonSerializer.Serialize(new
        {
            Policy = BoundaryPolicy, Cutoff = cutoff, AdjustedSessions = evidence.Adjusted, OmittedBackupRecords = evidence.Omitted, plan.PlanSha256, plan.Blockers, plan.Warnings, plan.AppTargets
        }));
        var result = Path.Combine(root, "result.db");
        var package = new KeepLaterLivePackage(root, result, "", sourceHash,
            KeepLaterStagingBuilder.Hash(capture.SettingsSnapshot), "", "", plan, evidence.Adjusted, evidence.Omitted)
        { SessionReview = evidence.Sessions, AppReview = Array.AsReadOnly(appReview), BackupAppOptions = Array.AsReadOnly(options) };
        return analysisOnly || plan.HasUnresolvedIssues ? package : package.PrepareForApply(capture, safety, progress);
    }

    internal KeepLaterLivePackage PrepareForApply(KeepLaterPreparationCapture capture, string? externalZip,
        IProgress<KeepLaterBuildStage>? progress = null)
    {
        if (Preparation.HasUnresolvedIssues) throw new InvalidOperationException("Unresolved restore blockers.");
        progress?.Report(KeepLaterBuildStage.BuildResult);
        var result = KeepLaterStagingBuilder.Build(Path.Combine(DirectoryPath, "normalized-backup.db"),
            Path.Combine(DirectoryPath, "normalized-current.db"), ResultPath, Preparation);
        if (externalZip is null) return this with { ResultHash = result.Sha256 };
        KeepLaterStagingBuilder.CheckReparsePoints(externalZip);
        progress?.Report(KeepLaterBuildStage.CreateSafetyBackup);
        var original = Path.Combine(DirectoryPath, "original");
        Directory.CreateDirectory(original);
        File.Copy(capture.CurrentSnapshot, Path.Combine(original, "timepilot.db"));
        File.Copy(capture.SettingsSnapshot, Path.Combine(original, "settings.json"));
        if (KeepLaterStagingBuilder.Hash(Path.Combine(original, "settings.json")) != SettingsHash)
            throw new InvalidDataException("Captured settings changed before safety backup.");
        KeepLaterStagingBuilder.ValidateSnapshot(Path.Combine(original, "timepilot.db"));
        var stagedZip = Path.Combine(DirectoryPath, "safety-staging.zip");
        // Keep the final filename exclusive; never replace an existing user backup.
        try
        {
            var service = new DataBackupService(original);
            service.CreateBackup(stagedZip, DateTimeOffset.UtcNow);
            var temp = externalZip + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var reserved = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            try
            {
                File.Copy(stagedZip, temp, overwrite: true);
                var hash = KeepLaterStagingBuilder.Hash(temp);
                if (hash != KeepLaterStagingBuilder.Hash(stagedZip)) throw new InvalidDataException("Safety backup copy changed.");
                File.Move(temp, externalZip, overwrite: false);
                return this with { ResultHash = result.Sha256, SafetyPath = externalZip, SafetyHash = hash };
            }
            finally { File.Delete(temp); }
        }
        finally { File.Delete(stagedZip); }
    }

    // Normalize copies, never the live DB. No end time is invented for an unobserved open session.
    private static int Normalize(string path, DateTimeOffset cutoff, DateTimeOffset observedAt, bool before,
        List<RestoreSessionReview> review, out int omitted)
    {
        using var connection = Open(path);
        using var tx = connection.BeginTransaction();
        var changes = 0;
        omitted = 0;
        string[] tables = ["system_events", "foreground_sessions", "idle_sessions", "process_runtime_sessions", "app_runtime_sessions"];
        foreach (var table in tables)
        {
            var point = table == "system_events";
            var observation = table == "app_runtime_sessions" ? "last_heartbeat_at" : table is "foreground_sessions" or "process_runtime_sessions" ? "last_observed_at" : null;
            var rows = new List<(long Id, DateTimeOffset Start, DateTimeOffset? End, DateTimeOffset? Last, long? Duration)>();
            using (var read = connection.CreateCommand())
            {
                read.Transaction = tx;
                read.CommandText = point ? $"SELECT id,occurred_at,NULL,NULL,NULL FROM {table};"
                    : $"SELECT id,started_at,ended_at,{observation ?? "NULL"},duration_ms FROM {table};";
                using var r = read.ExecuteReader();
                while (r.Read()) rows.Add((r.GetInt64(0), Time(r.GetString(1)), r.IsDBNull(2) ? null : Time(r.GetString(2)),
                    r.IsDBNull(3) ? null : Time(r.GetString(3)), r.IsDBNull(4) ? null : r.GetInt64(4)));
            }
            foreach (var row in rows)
            {
                if (row.Start > observedAt || row.End < row.Start || row.End > observedAt || row.Last < row.Start || row.Last > observedAt || row.Duration < 0)
                    throw new InvalidDataException("Invalid session timestamps or duration.");
                if (before && row.Start >= cutoff)
                {
                    Command(connection, tx, $"DELETE FROM {table} WHERE id=$id;", row.Id);
                    omitted++;
                    continue;
                }
                if (point) continue;
                var end = row.End;
                if (end is null)
                {
                    // Leave unresolved rows intact so preparation reports a blocker instead of throwing.
                    if (row.Last is null)
                    {
                        review.Add(new(before, table, row.Id, row.Start, null, null, null, null, true));
                        continue;
                    }
                    end = row.Last;
                }
                var start = row.Start;
                if (before && end > cutoff) end = cutoff;
                if (!before && start < cutoff && end > cutoff) start = cutoff;
                if (start == row.Start && end == row.End) continue;
                var retained = before || start >= cutoff;
                review.Add(new(before, table, row.Id, row.Start, row.End, row.Last,
                    retained ? start : null, retained ? end : null, false));
                var duration = Math.Max(0, (long)(end!.Value - start).TotalMilliseconds);
                if (row.Duration is { } existing) duration = Math.Min(existing, duration);
                using var update = connection.CreateCommand();
                update.Transaction = tx;
                update.CommandText = $"UPDATE {table} SET started_at=$start,ended_at=$end,duration_ms=$duration"
                    + (observation is null ? "" : $",{observation}=$observed")
                    + (table == "process_runtime_sessions" ? ",first_observed_at=$start" : "")
                    + (table == "app_runtime_sessions" ? ",shutdown_reason='restore-boundary'" : "")
                    + " WHERE id=$id;";
                update.Parameters.AddWithValue("$start", start.ToUniversalTime().ToString("O"));
                update.Parameters.AddWithValue("$end", end.Value.ToUniversalTime().ToString("O"));
                update.Parameters.AddWithValue("$duration", duration);
                var last = row.Last ?? end.Value;
                if (last < start) last = start;
                if (last > end.Value) last = end.Value;
                update.Parameters.AddWithValue("$observed", last.ToUniversalTime().ToString("O"));
                update.Parameters.AddWithValue("$id", row.Id);
                update.ExecuteNonQuery();
                changes++;
            }
        }
        tx.Commit();
        return changes;
    }

    private static DateTimeOffset Time(string text)
    {
        if (!(text.EndsWith('Z') || text.LastIndexOf('+') > 9 || text.LastIndexOf('-') > 9)
            || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            throw new InvalidDataException("Restore requires timestamps with explicit offsets.");
        return value;
    }
    private static string HashShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    }
    private static SqliteConnection Open(string path)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false, ForeignKeys = true }.ToString());
        try { c.Open(); return c; } catch { c.Dispose(); throw; }
    }
    private static void Command(SqliteConnection c, SqliteTransaction tx, string sql, long id)
    {
        using var command = c.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }
}
