using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal sealed record ForegroundLiveImportResult(bool ReviewRequired, int AddedIntervals, int AddedIdle = 0, int AddedProcess = 0,
    int AddedRecorder = 0, int AddedEvents = 0, string? SafetyBackupPath = null);

internal sealed class ForegroundImportBackupException(string? backupPath, Exception inner)
    : IOException(inner.Message, inner)
{
    internal string? BackupPath { get; } = backupPath;
}

internal static class CurrentFirstForegroundLiveImport
{
    public static ForegroundLiveImportResult Apply(string backupSnapshot, string currentDatabase,
        CurrentFirstForegroundPreview approvedPreview, ForegroundOverlapPolicy policy, string? safetyBackupDirectory = null,
        IProgress<DataBackupProgressStage>? backupProgress = null, bool requireSafetyBackup = false)
    {
        if (requireSafetyBackup && string.IsNullOrWhiteSpace(safetyBackupDirectory))
            throw new ForegroundImportBackupException(null, new ArgumentException("A safety backup folder is required."));

        var binding = approvedPreview.Binding ?? throw new InvalidOperationException("Review the import preview first.");
        if (AnalysisFailed(approvedPreview))
            throw new InvalidDataException("The activity import could not be verified.");
        var includeIdle = approvedPreview.IdleRows is not null;
        var approved = CurrentFirstForegroundStaging.Select(approvedPreview, policy);
        var approvedIdle = SelectIdle(approvedPreview);
        var approvedProcess = SelectProcess(approvedPreview);
        var approvedRecorder = SelectRecorder(approvedPreview);
        if (approved.Length == 0 && approvedIdle.Length == 0 && approvedProcess.Length == 0 && approvedRecorder.Length == 0)
            return new(false, 0);

        backupSnapshot = KeepLaterStagingBuilder.CheckSnapshot(backupSnapshot);
        currentDatabase = Path.GetFullPath(currentDatabase);
        KeepLaterStagingBuilder.CheckReparsePoints(currentDatabase);
        if (string.Equals(backupSnapshot, currentDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The backup must be separate from the current database.");
        using var backupLease = new FileStream(backupSnapshot, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (KeepLaterStagingBuilder.Hash(backupSnapshot) != binding.BackupHash)
            return new(true, 0);
        using var backup = CurrentFirstForegroundPreview.Open(backupSnapshot);
        using var current = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = currentDatabase, Mode = SqliteOpenMode.ReadWrite, Pooling = false,
            ForeignKeys = true, DefaultTimeout = 3
        }.ToString());
        current.Open();
        using (var pragma = current.CreateCommand())
        {
            pragma.CommandText = "PRAGMA trusted_schema=OFF;";
            pragma.ExecuteNonQuery();
        }

        // No other writer can change the approved intervals between comparing and appending.
        using var transaction = current.BeginTransaction(deferred: false);
        var latest = CurrentFirstForegroundPreview.ReadConnections(backup, current, DateTimeOffset.UtcNow, transaction, includeIdle,
            includeProcess: approvedPreview.ProcessRows is not null, includeRecorder: approvedPreview.Recorder is not null, period: binding.Period);
        if (AnalysisFailed(latest)) return new(true, 0);
        var selected = CurrentFirstForegroundStaging.Select(latest, policy);
        var idle = SelectIdle(latest);
        var process = SelectProcess(latest);
        var recorder = SelectRecorder(latest);
        if (!approvedIdle.SequenceEqual(idle) || !approvedProcess.SequenceEqual(process)
            || approvedRecorder.Length != recorder.Length || !approvedRecorder.Zip(recorder).All(pair =>
                pair.First.Entry == pair.Second.Entry && pair.First.Events.SequenceEqual(pair.Second.Events))
            || approved.Length != selected.Length || !approved.Zip(selected).All(pair =>
            pair.First.Payload == pair.Second.Payload
            && pair.First.Plan.BackupId == pair.Second.Plan.BackupId
            && pair.First.Plan.Decision == pair.Second.Plan.Decision
            && pair.First.Plan.Segments.SequenceEqual(pair.Second.Plan.Segments)))
            return new(true, 0);

        using (var guard = current.CreateCommand())
        {
            guard.Transaction = transaction;
            guard.CommandText = """
                SELECT 1 FROM sqlite_schema WHERE type='trigger'
                    AND lower(tbl_name) IN ('apps','app_categories','foreground_sessions','idle_sessions','process_runtime_sessions',
                        'app_runtime_sessions','system_events') LIMIT 1;
                """;
            if (guard.ExecuteScalar() is not null)
                throw new InvalidDataException("Unexpected triggers on the foreground import tables.");
        }

        string? safetyBackupPath = null;
        try
        {
            // Keep the writer reservation while the backup service reads the unchanged DB on its own connection.
            if (safetyBackupDirectory is not null)
                safetyBackupPath = CreateSafetyBackup(currentDatabase, safetyBackupDirectory, backupProgress);
            var missingApps = CurrentFirstForegroundStaging.CreateMissingApps(current, transaction,
                CurrentFirstForegroundStaging.AppSegments(selected).Concat(
                    idle.Where(entry => entry.App is not null).Select(entry => (entry.App!, entry.Segment)))
                    .Concat(process.Select(entry => (entry.App, entry.Segment))));
            var added = CurrentFirstForegroundStaging.Append(current, transaction, selected, missingApps);
            if (idle.Length != 0) CurrentFirstIdlePreview.Append(current, transaction, idle, missingApps);
            if (process.Length != 0) CurrentFirstProcessPreview.Append(current, transaction, process, missingApps);
            if (recorder.Length != 0) CurrentFirstRecorderPreview.Append(current, transaction, recorder);
            transaction.Commit();
            return new(false, added.Count, idle.Length, process.Length, recorder.Length, recorder.Sum(row => row.Events.Count), safetyBackupPath);
        }
        catch (Exception ex) when (safetyBackupDirectory is not null
            && ex is IOException or UnauthorizedAccessException or InvalidOperationException or SqliteException or TimeoutException or ArgumentException)
        {
            throw new ForegroundImportBackupException(safetyBackupPath, ex);
        }
    }

    private static string CreateSafetyBackup(string database, string directory, IProgress<DataBackupProgressStage>? progress)
    {
        if (!Path.IsPathFullyQualified(directory))
            throw new ArgumentException("The safety backup directory must be absolute.");
        if (!string.Equals(Path.GetFileName(database), "timepilot.db", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The current database is not at the expected backup path.");
        var folder = Path.GetFullPath(directory);
        KeepLaterStagingBuilder.CheckReparsePoints(folder);
        var now = DateTimeOffset.UtcNow;
        var output = Path.Combine(folder, $"ActiveLogbook-before-import-{now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.zip");
        new DataBackupService(Path.GetDirectoryName(database)!).CreateBackup(output, now, progress,
            overwrite: false, includeLogs: false, requireDatabase: true);
        return output;
    }

    private static IdleImportEntry[] SelectIdle(CurrentFirstForegroundPreview preview) =>
        preview.IdleRows?.Where(row => row.Decision == IdleImportDecision.AddWhole)
            .Select(row => row.Entry ?? throw new InvalidDataException("An idle import candidate is missing its data.")).ToArray() ?? [];

    private static ProcessImportEntry[] SelectProcess(CurrentFirstForegroundPreview preview) =>
        preview.ProcessRows?.Where(row => row.CandidateCount > 0)
            .SelectMany(row => row.Entries ?? throw new InvalidDataException("A process import candidate is missing its data.")).ToArray() ?? [];

    internal static bool AnalysisFailed(CurrentFirstForegroundPreview preview) =>
        preview.IdleAnalysisUnavailable || preview.ProcessAnalysisUnavailable || preview.RecorderAnalysisUnavailable;

    private static RecorderPreviewRow[] SelectRecorder(CurrentFirstForegroundPreview preview) =>
        preview.Recorder?.Rows.Where(row => row.Entry is not null).ToArray() ?? [];
}
