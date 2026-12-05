using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal enum ProcessImportDecision
{
    AddWhole, Unclosed, Invalid, UnresolvedApp, CurrentDuplicate, CurrentIdentityConflict, BackupIdentityConflict, PeriodBoundary,
    RecorderRunning, AddGapSegments, UnverifiedGap
}

internal sealed record ProcessImportEntry(long BackupId, ForegroundImportSegment Segment, ForegroundImportPayload App,
    long Pid, long? Duration, DateTimeOffset First, DateTimeOffset Last, long? Scope, long? HasWindow, long? UserSession,
    bool EndUnconfirmed);

internal sealed record ProcessAppMatchDetail(ForegroundAppMatchIssue Issue, string? BackupPath, IReadOnlyList<string?> CurrentPaths);
internal sealed record ProcessAppTarget(string Name, ForegroundImportPayload? Target, ProcessAppMatchDetail? MatchDetail = null);

internal sealed record ProcessPreviewRow(DateTimeOffset? Start, DateTimeOffset? End, string App, long Pid,
    ProcessImportDecision Decision, IReadOnlyList<ProcessImportEntry>? Entries = null,
    bool EndUnconfirmed = false, ProcessAppMatchDetail? MatchDetail = null)
{
    internal int CandidateCount => Decision switch
    {
        ProcessImportDecision.AddWhole => 1,
        ProcessImportDecision.AddGapSegments => Entries?.Count ?? 0,
        _ => 0
    };
}

internal static class CurrentFirstProcessPreview
{
    private sealed record Row(long Id, long AppId, long Pid, DateTimeOffset? Start, DateTimeOffset? End,
        DateTimeOffset? First, DateTimeOffset? Last, long? Duration, long? Scope, long? Window, long? User, bool Invalid,
        bool EndUnconfirmed);

    internal static IReadOnlyList<ProcessPreviewRow> Analyze(SqliteConnection backup, SqliteConnection current,
        SqliteTransaction? transaction, IReadOnlyDictionary<long, ProcessAppTarget> apps,
        DateTimeOffset observedAt, BackupImportPeriod? period = null)
    {
        var rows = Read(backup, period).Select(BoundOpenBackup).OrderBy(row => row.Start).ThenBy(row => row.Id).ToArray();
        var valid = rows.Where(Valid).ToArray();
        var recorderCoverage = new CurrentFirstForegroundImport.IntervalIndex(ReadRecorderCoverage(current, transaction, observedAt));
        var backupConflicts = valid.GroupBy(row => (row.AppId, row.Pid)).Where(group => group.Count() > 1).SelectMany(group =>
            CurrentFirstForegroundImport.FindOverlappingIds(group.Select(Interval).ToArray())
                .Concat(group.GroupBy(row => row.Start).Where(sameStart => sameStart.Count() > 1)
                    .SelectMany(sameStart => sameStart.Select(row => row.Id)))).ToHashSet();
        var currentKeys = valid.Select(row => (AppId: apps.GetValueOrDefault(row.AppId)?.Target?.CurrentAppId, row.Pid))
            .Where(key => key.AppId.HasValue).Select(key => (key.AppId!.Value, key.Pid)).ToHashSet();
        var currentByIdentity = Read(current, period, transaction, currentKeys)
            .GroupBy(row => (row.AppId, row.Pid)).ToDictionary(group => group.Key, group =>
            {
                var intervals = group.Select(row =>
                {
                    // An open row only provides evidence through its last observation.
                    if (row.End is null && row.Last.HasValue) row = row with { End = row.Last };
                    if (!Valid(row)) throw new InvalidDataException("Current process activity has invalid observations.");
                    return Interval(row);
                }).ToArray();
                return (Starts: intervals.Select(row => row.Start).ToHashSet(),
                    Intervals: new CurrentFirstForegroundImport.IntervalIndex(intervals));
            });
        return Array.AsReadOnly(rows.Select(row =>
        {
            var app = apps.GetValueOrDefault(row.AppId);
            var decision = row.End is null && !row.Invalid && row.Start <= observedAt && (row.First is null || row.Last is null)
                ? ProcessImportDecision.Unclosed
                : !Valid(row) ? ProcessImportDecision.Invalid
                : period is not null && !period.Includes(row.Start, row.End) ? ProcessImportDecision.PeriodBoundary
                : app?.Target is null ? ProcessImportDecision.UnresolvedApp
                : backupConflicts.Contains(row.Id) ? ProcessImportDecision.BackupIdentityConflict
                : ProcessImportDecision.AddWhole;
            if (decision != ProcessImportDecision.AddWhole) return Preview(decision);
            var start = row.Start!.Value;
            var end = row.End!.Value;
            var covered = recorderCoverage.Overlap(AsCoverageQuery(row)).ToArray();
            if (covered.Length == 0)
            {
                var identity = CheckIdentity(Interval(row));
                return identity == ProcessImportDecision.AddWhole
                    ? Preview(identity, [Entry(new(start, end), row.First!.Value, row.Last!.Value, row.Duration)])
                    : Preview(identity);
            }
            if (start == end) return Preview(ProcessImportDecision.RecorderRunning);

            var gaps = new List<ForegroundImportSegment>();
            var cursor = start;
            foreach (var occupied in covered)
            {
                if (cursor < occupied.Start) gaps.Add(new(cursor, occupied.Start));
                if (occupied.End > cursor) cursor = occupied.End;
            }
            if (cursor < end) gaps.Add(new(cursor, end));
            if (gaps.Count == 0) return Preview(ProcessImportDecision.RecorderRunning);
            if (row.Duration.HasValue && row.Duration != CurrentFirstForegroundPreview.ElapsedMs(start, end))
                return Preview(ProcessImportDecision.UnverifiedGap);

            var entries = new List<ProcessImportEntry>();
            var skipped = ProcessImportDecision.UnverifiedGap;
            foreach (var gap in gaps)
            {
                // Only carry over the part bounded by observations; do not extend an observed span into a gap.
                var first = gap.Start > row.First!.Value ? gap.Start : row.First.Value;
                var last = gap.End < row.Last!.Value ? gap.End : row.Last.Value;
                if (first >= last) continue;
                var identity = CheckIdentity(new(row.Id, "process", first, last));
                if (identity != ProcessImportDecision.AddWhole)
                {
                    if (skipped != ProcessImportDecision.CurrentIdentityConflict) skipped = identity;
                    continue;
                }
                entries.Add(Entry(new(first, last), first, last,
                    row.Duration.HasValue ? CurrentFirstForegroundPreview.ElapsedMs(first, last) : null));
            }
            return entries.Count > 0 ? Preview(ProcessImportDecision.AddGapSegments, entries.AsReadOnly()) : Preview(skipped);

            ProcessImportDecision CheckIdentity(ForegroundImportRecord interval) =>
                app!.Target!.CurrentAppId is { } appId && currentByIdentity.TryGetValue((appId, row.Pid), out var existing)
                    ? existing.Starts.Contains(interval.Start) ? ProcessImportDecision.CurrentDuplicate
                    : existing.Intervals.Overlap(interval).Any() ? ProcessImportDecision.CurrentIdentityConflict
                    : ProcessImportDecision.AddWhole
                : ProcessImportDecision.AddWhole;

            ProcessPreviewRow Preview(ProcessImportDecision reason, IReadOnlyList<ProcessImportEntry>? entries = null) =>
                new(row.Start, row.End, app?.Name ?? "-", row.Pid, reason, entries, row.EndUnconfirmed,
                    reason == ProcessImportDecision.UnresolvedApp
                        ? app?.MatchDetail ?? new(ForegroundAppMatchIssue.MissingBackupApp, null, []) : null);

            ProcessImportEntry Entry(ForegroundImportSegment segment, DateTimeOffset first, DateTimeOffset last, long? duration) =>
                new(row.Id, segment, app!.Target!, row.Pid, duration, first, last, row.Scope, row.Window, row.User, row.EndUnconfirmed);
        }).ToArray());

        static ForegroundImportRecord Interval(Row row) => new(row.Id, "process", row.Start!.Value, row.End!.Value);
        static ForegroundImportRecord AsCoverageQuery(Row row)
        {
            var interval = Interval(row);
            // Test points against half-open recorder intervals, including their start but not their end.
            return interval.Start == interval.End && interval.End < DateTimeOffset.MaxValue
                ? interval with { End = interval.End.ToUniversalTime().AddTicks(1) } : interval;
        }
        bool Valid(Row row) => !row.Invalid && row.Start is { } start && row.End is { } end && start <= end && end <= observedAt
            && row.First is { } first && row.Last is { } last && start <= first && first <= last && last <= end
            && (!row.EndUnconfirmed || last == end)
            && (row.Duration is null || row.Duration >= 0 && row.Duration <= CurrentFirstForegroundPreview.ElapsedMs(start, end))
            && row.Pid > 0 && row.Pid <= int.MaxValue && (row.Scope is null or 0 or 1 or 2)
            && (row.Window is null or 0 or 1) && (row.User is null or 0 or 1);
    }

    private static Row BoundOpenBackup(Row row)
    {
        if (row.Invalid || row.End is not null || row.Start is not { } start || row.First is not { } first
            || row.Last is not { } last || first < start || last < first) return row;
        return row with
        {
            Start = first,
            End = last,
            Duration = row.Duration ?? CurrentFirstForegroundPreview.ElapsedMs(first, last),
            EndUnconfirmed = true
        };
    }

    private static IEnumerable<ForegroundImportRecord> ReadRecorderCoverage(SqliteConnection connection,
        SqliteTransaction? transaction, DateTimeOffset observedAt)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id, started_at, ended_at FROM app_runtime_sessions;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var invalid = false;
            var start = CurrentFirstForegroundPreview.Parse(reader, 1, ref invalid);
            var end = CurrentFirstForegroundPreview.Parse(reader, 2, ref invalid);
            if (invalid || start is null || start > observedAt || end < start || end > observedAt)
                throw new InvalidDataException("Current recorder activity has an invalid interval.");
            // The timeline treats an open recorder session as running through the analysis time.
            var coveredEnd = end ?? (observedAt < DateTimeOffset.MaxValue ? observedAt.ToUniversalTime().AddTicks(1) : observedAt);
            if (start < coveredEnd)
                yield return new(reader.GetInt64(0), "recorder", start.Value, coveredEnd);
        }
    }

    private static IEnumerable<Row> Read(SqliteConnection connection, BackupImportPeriod? period, SqliteTransaction? transaction = null,
        IReadOnlySet<(long AppId, long Pid)>? identities = null)
    {
        if (identities?.Count == 0) yield break;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var hasEndUnconfirmed = TimePilotStorage.ColumnExists(connection, "process_runtime_sessions", "end_unconfirmed", transaction);
        command.CommandText = $"""
            SELECT id,app_id,process_id,started_at,ended_at,first_observed_at,last_observed_at,duration_ms,
                   tracking_scope,has_main_window,is_current_session_process,{(hasEndUnconfirmed ? "end_unconfirmed" : "0")}
            FROM process_runtime_sessions;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var invalid = false;
            var appId = reader.GetInt64(1);
            var pid = Number(2) ?? 0;
            if (identities is not null && !identities.Contains((appId, pid))) continue;
            var start = CurrentFirstForegroundPreview.Parse(reader, 3, ref invalid);
            var end = CurrentFirstForegroundPreview.Parse(reader, 4, ref invalid);
            var first = CurrentFirstForegroundPreview.Parse(reader, 5, ref invalid);
            var last = CurrentFirstForegroundPreview.Parse(reader, 6, ref invalid);
            if (period is not null && !period.Intersects(start, end ?? last)) continue;
            var duration = Number(7);
            var scope = Number(8);
            var window = Number(9);
            var user = Number(10);
            var endUnconfirmed = Number(11);
            yield return new(reader.GetInt64(0), appId, pid, start, end, first, last, duration, scope, window, user,
                invalid || endUnconfirmed is not (0 or 1), endUnconfirmed == 1);

            long? Number(int column)
            {
                var value = reader.GetValue(column);
                if (value is long number) return number;
                if (value is not DBNull) invalid = true;
                return null;
            }
        }
    }

    internal static void Append(SqliteConnection connection, SqliteTransaction transaction, IEnumerable<ProcessImportEntry> entries,
        IReadOnlyDictionary<long, long> newApps)
    {
        TimePilotStorage.EnsureProcessEndUnconfirmedColumn(connection, transaction);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO process_runtime_sessions(app_id,process_id,started_at,ended_at,duration_ms,
                first_observed_at,last_observed_at,tracking_scope,has_main_window,is_current_session_process,end_unconfirmed)
            VALUES($app,$pid,$start,$end,$duration,$first,$last,$scope,$window,$user,$endUnconfirmed);
            """;
        var parameters = new[] { "$app", "$pid", "$start", "$end", "$duration", "$first", "$last", "$scope", "$window", "$user", "$endUnconfirmed" }
            .Select(name => command.Parameters.AddWithValue(name, DBNull.Value)).ToArray();
        foreach (var row in entries)
        {
            object?[] values = [row.App.CurrentAppId ?? newApps[row.App.BackupAppId], row.Pid,
                CurrentFirstForegroundStaging.Format(row.Segment.Start), CurrentFirstForegroundStaging.Format(row.Segment.End),
                row.Duration, CurrentFirstForegroundStaging.Format(row.First), CurrentFirstForegroundStaging.Format(row.Last),
                row.Scope, row.HasWindow, row.UserSession, row.EndUnconfirmed ? 1 : 0];
            for (var i = 0; i < values.Length; i++) parameters[i].Value = values[i] ?? DBNull.Value;
            command.ExecuteNonQuery();
        }
    }
}
