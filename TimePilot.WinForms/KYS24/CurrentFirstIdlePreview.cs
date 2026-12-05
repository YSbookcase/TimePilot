using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal enum IdleImportDecision
{
    AddWhole, CurrentActivityOverlap, BackupForegroundOverlap, BackupIdleOverlap,
    UnclosedBackup, InvalidInterval, UnresolvedApp, PeriodBoundary
}

internal sealed record IdlePreviewRow(DateTimeOffset? Start, DateTimeOffset? End, string App, IdleImportDecision Decision)
{
    internal IdleImportEntry? Entry { get; init; }
}

internal sealed record IdleImportEntry(long BackupId, ForegroundImportSegment Segment, long? DurationMs, long ThresholdMs,
    ForegroundImportPayload? App);

internal static class CurrentFirstIdlePreview
{
    private sealed record Idle(long Id, long? AppId, DateTimeOffset? Start, DateTimeOffset? End, long? Duration,
        long? Threshold, bool Invalid);

    internal static ForegroundImportRecord[] ReadCurrent(SqliteConnection current, SqliteTransaction? transaction, DateTimeOffset observedAt,
        BackupImportPeriod? period = null) =>
        Read(current, transaction).Select(row =>
        {
            if (row.Invalid || row.Start is not { } start || start > observedAt || row.End < start || row.End > observedAt)
                throw new InvalidDataException("Current idle data contains an invalid interval.");
            return new ForegroundImportRecord(row.Id, "idle", start, row.End ?? observedAt);
        }).Where(row => period is null || period.Intersects(row.Start, row.End)).ToArray();

    internal static IReadOnlyList<IdlePreviewRow> Analyze(SqliteConnection backup, IEnumerable<ForegroundImportRecord> currentIdle,
        IEnumerable<ForegroundImportRecord> currentForeground, IEnumerable<ForegroundImportRecord> backupForeground,
        IReadOnlyDictionary<long, (string Name, ForegroundImportPayload? Target)> apps, DateTimeOffset observedAt, BackupImportPeriod? period = null)
    {
        var rows = Read(backup).Where(row => period is null || period.Intersects(row.Start, row.End))
            .OrderBy(row => row.Start).ThenBy(row => row.Id).ToArray();
        var candidates = rows.Where(Valid).Select(row => new ForegroundImportRecord(row.Id, "idle", row.Start!.Value, row.End!.Value)).ToArray();
        var currentPlan = CurrentFirstForegroundImport.Analyze(currentForeground.Concat(currentIdle), candidates)
            .ToDictionary(row => row.BackupId);
        var backupPlan = CurrentFirstForegroundImport.Analyze(backupForeground, candidates).ToDictionary(row => row.BackupId);
        return Array.AsReadOnly(rows.Select(row =>
        {
            var app = row.AppId is { } id ? apps.GetValueOrDefault(id) : default;
            var decision = !Valid(row) ? row.End is null && !row.Invalid && row.Start is not null
                ? IdleImportDecision.UnclosedBackup : IdleImportDecision.InvalidInterval
                : period is not null && !period.Includes(row.Start, row.End) ? IdleImportDecision.PeriodBoundary
                : currentPlan[row.Id].Decision == ForegroundImportDecision.OverlappingBackupRows ? IdleImportDecision.BackupIdleOverlap
                : currentPlan[row.Id].Decision != ForegroundImportDecision.AddWhole ? IdleImportDecision.CurrentActivityOverlap
                : backupPlan[row.Id].Decision != ForegroundImportDecision.AddWhole ? IdleImportDecision.BackupForegroundOverlap
                : row.AppId is not null && app.Target is null ? IdleImportDecision.UnresolvedApp
                : IdleImportDecision.AddWhole;
            return new IdlePreviewRow(row.Start, row.End, app.Name ?? "-", decision)
            {
                Entry = decision == IdleImportDecision.AddWhole
                    ? new(row.Id, new(row.Start!.Value, row.End!.Value), row.Duration, row.Threshold!.Value, app.Target) : null
            };
        }).ToArray());

        bool Valid(Idle row) => !row.Invalid && row.Threshold is not null && row.Start < row.End && row.End <= observedAt;
    }

    private static IEnumerable<Idle> Read(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id, foreground_app_id, started_at, ended_at, duration_ms, threshold_ms FROM idle_sessions;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var invalid = false;
            var start = CurrentFirstForegroundPreview.Parse(reader, 2, ref invalid);
            var end = CurrentFirstForegroundPreview.Parse(reader, 3, ref invalid);
            if (reader.GetValue(4) is not (long or DBNull) || reader.GetValue(5) is not (long or DBNull)
                || reader.GetValue(4) is long duration && (duration < 0 || start is { } first && end is { } last
                    && duration > CurrentFirstForegroundPreview.ElapsedMs(first, last))
                || reader.GetValue(5) is long threshold && threshold < 0)
                invalid = true;
            yield return new(reader.GetInt64(0), reader.IsDBNull(1) ? null : reader.GetInt64(1), start, end,
                reader.GetValue(4) as long?, reader.GetValue(5) as long?, invalid);
        }
    }

    internal static void Append(SqliteConnection connection, SqliteTransaction transaction,
        IEnumerable<IdleImportEntry> entries, IReadOnlyDictionary<long, long> newApps)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO idle_sessions(started_at,ended_at,duration_ms,threshold_ms,foreground_app_id)
            VALUES($start,$end,$duration,$threshold,$app);
            """;
        var start = command.Parameters.Add("$start", SqliteType.Text);
        var end = command.Parameters.Add("$end", SqliteType.Text);
        var duration = command.Parameters.Add("$duration", SqliteType.Integer);
        var threshold = command.Parameters.Add("$threshold", SqliteType.Integer);
        var app = command.Parameters.Add("$app", SqliteType.Integer);
        foreach (var entry in entries)
        {
            start.Value = CurrentFirstForegroundStaging.Format(entry.Segment.Start);
            end.Value = CurrentFirstForegroundStaging.Format(entry.Segment.End);
            duration.Value = (object?)entry.DurationMs ?? DBNull.Value;
            threshold.Value = entry.ThresholdMs;
            app.Value = entry.App is { } target ? target.CurrentAppId ?? newApps[target.BackupAppId] : DBNull.Value;
            command.ExecuteNonQuery();
        }
    }
}
