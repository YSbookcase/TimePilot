using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal enum ForegroundAppMatchIssue { MissingBackupApp, DuplicateBackupName, DuplicateCurrentName, MissingPath, DifferentPath }

internal sealed record ForegroundPreviewRow(string App, DateTimeOffset? Start, DateTimeOffset? End,
    ForegroundImportRow Default, ForegroundImportRow WithEdges)
{
    internal ForegroundImportPayload? Payload { get; init; }
    internal ForegroundAppMatchIssue? AppMatchIssue { get; init; }
    internal bool EndUnconfirmed { get; init; }
}

internal sealed record ForegroundImportPayload(long BackupAppId, long? CurrentAppId, string Process, string Display,
    string? Path, long? DurationMs, DateTimeOffset? LastObservation, ImportedAppCategory? Category = null, bool EndUnconfirmed = false);
internal sealed record ForegroundSnapshotBinding(string BackupHash, string CurrentHash, DateTimeOffset ObservedAt,
    BackupImportPeriod? Period = null);

internal sealed record CurrentFirstForegroundPreview(IReadOnlyList<ForegroundPreviewRow> Rows)
{
    internal ForegroundSnapshotBinding? Binding { get; init; }
    internal IReadOnlyList<IdlePreviewRow>? IdleRows { get; init; }
    internal bool IdleAnalysisUnavailable { get; init; }
    internal IReadOnlyList<ProcessPreviewRow>? ProcessRows { get; init; }
    internal bool ProcessAnalysisUnavailable { get; init; }
    internal RecorderPreview? Recorder { get; init; }
    internal bool RecorderAnalysisUnavailable { get; init; }

    public static CurrentFirstForegroundPreview Analyze(string zip, string currentDb, string currentSettings)
    {
        using var capture = KeepLaterPreparationCapture.Capture(zip, currentDb, currentSettings, DateTimeOffset.UtcNow, allowMissingCurrentSettings: true);
        return Read(capture.BackupSnapshot, capture.CurrentSnapshot, DateTimeOffset.UtcNow);
    }

    internal static CurrentFirstForegroundPreview Read(string backupDb, string currentDb, DateTimeOffset observedAt,
        bool includeIdle = false, bool includeProcess = false, bool includeRecorder = false, BackupImportPeriod? period = null)
    {
        KeepLaterStagingBuilder.CheckSnapshot(backupDb);
        KeepLaterStagingBuilder.CheckSnapshot(currentDb);
        using var backupLease = new FileStream(backupDb, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var currentLease = new FileStream(currentDb, FileMode.Open, FileAccess.Read, FileShare.Read);
        var binding = new ForegroundSnapshotBinding(KeepLaterStagingBuilder.Hash(backupDb), KeepLaterStagingBuilder.Hash(currentDb), observedAt, period);
        using var current = Open(currentDb);
        using var backup = Open(backupDb);
        return ReadConnections(backup, current, observedAt, includeIdle: includeIdle, includeProcess: includeProcess,
            includeRecorder: includeRecorder, period: period) with { Binding = binding };
    }

    internal static CurrentFirstForegroundPreview ReadConnections(SqliteConnection backup, SqliteConnection current,
        DateTimeOffset observedAt, SqliteTransaction? currentTransaction = null, bool includeIdle = false, bool includeProcess = false,
        bool includeRecorder = false, BackupImportPeriod? period = null)
    {
        var currentApps = ReadApps(current, currentTransaction).ToLookup(a => a.Process, StringComparer.OrdinalIgnoreCase);
        var backupApps = ReadApps(backup, readCategories: true);
        var categoryTargets = backupApps.Any(app => app.CategoryId.HasValue)
            ? CurrentFirstImportCategories.Resolve(backup, current, currentTransaction) : null;
        var backupNames = backupApps.ToLookup(a => a.Process, StringComparer.OrdinalIgnoreCase);
        var appsById = backupApps.ToDictionary(a => a.Id);
        var keys = new Dictionary<long, string?>();
        var currentIds = new Dictionary<long, long>();
        var matchIssues = new Dictionary<long, ForegroundAppMatchIssue>();
        foreach (var app in backupApps)
        {
            var matches = currentApps[app.Process];
            var match = matches.Count() == 1 ? matches.First() : null;
            ForegroundAppMatchIssue? issue = backupNames[app.Process].Count() != 1 ? ForegroundAppMatchIssue.DuplicateBackupName
                : !matches.Any() ? null
                : match is null ? ForegroundAppMatchIssue.DuplicateCurrentName
                : string.IsNullOrWhiteSpace(match.Path) || string.IsNullOrWhiteSpace(app.Path) ? ForegroundAppMatchIssue.MissingPath
                : !KnownSamePath(match.Path, app.Path) ? ForegroundAppMatchIssue.DifferentPath : null;
            if (issue is { } reason) matchIssues[app.Id] = reason;
            keys[app.Id] = issue is not null ? null : match is null ? $"backup:{app.Id}" : $"current:{match.Id}";
            if (match is not null && issue is null) currentIds[app.Id] = match.Id;
        }

        ForegroundImportPayload? Target(App app, long? duration = null, DateTimeOffset? last = null)
        {
            if (keys[app.Id] is null) return null;
            long? currentId = currentIds.TryGetValue(app.Id, out var id) ? id : null;
            var category = currentId is null && app.CategoryId is { } categoryId
                ? categoryTargets?.GetValueOrDefault(categoryId) : null;
            return new(app.Id, currentId, app.Process, app.Display, app.Path, duration, last, category);
        }

        var currentRows = ReadSessions(current, currentTransaction).ToArray();
        // The newest open session can still be recording after its last persisted observation.
        var newest = currentRows.Where(row => row.End is null).MaxBy(row => row.Start);
        var baseline = currentRows.Select(row =>
        {
            if (row.Invalid || row.Start is not { } start || start > observedAt || row.End > observedAt || row.Last > observedAt
                || row.End < start || row.Last < start)
                throw new InvalidDataException("Current foreground data contains an invalid timestamp; preview was not built.");
            var end = row.End ?? (row.Id == newest?.Id ? observedAt : row.Last ?? observedAt);
            // The read-only preview cannot establish a missing end. Protect that span without identifying its app.
            return new ForegroundImportRecord(row.Id, row.AppId is { } id && (row.End is not null || row.Last.HasValue) ? $"current:{id}" : null,
                start, end);
        }).Where(row => period is null || period.Intersects(row.Start, row.End)).ToArray();
        var rows = ReadSessions(backup).Select(row => BoundBackupObservation(row, observedAt))
            .Where(row => period is null || period.Intersects(row.Start, row.End)).ToArray();
        var candidates = rows.Where(r => Usable(r, observedAt)).Select(r => new ForegroundImportRecord(
            r.Id, r.AppId is { } appId ? keys.GetValueOrDefault(appId) : null, r.Start!.Value, r.End!.Value)).ToArray();
        var defaultPlan = CurrentFirstForegroundImport.Analyze(baseline, candidates).ToDictionary(r => r.BackupId);
        var edgePlan = CurrentFirstForegroundImport.Analyze(baseline, candidates, ForegroundOverlapPolicy.KeepSameAppEdges).ToDictionary(r => r.BackupId);
        var currentPointIndex = new CurrentFirstForegroundImport.IntervalIndex(baseline.Where(r => r.Start == r.End && r.Start < DateTimeOffset.MaxValue).Select(AsPointQuery));
        var currentIndex = new CurrentFirstForegroundImport.IntervalIndex(baseline.Where(r => r.Start < r.End));
        var backupIndex = new CurrentFirstForegroundImport.IntervalIndex(candidates);
        var backupPoints = rows.Where(r => IsObservation(r, observedAt)).ToLookup(row => row.Start!.Value);
        var preview = new CurrentFirstForegroundPreview(Array.AsReadOnly(rows.OrderBy(r => r.Start).ThenBy(r => r.Id).Select(r =>
        {
            var invalid = new ForegroundImportRow(r.Id, r.End is null && !r.Invalid && r.Start is { } start && start <= observedAt && r.Last is null
                ? ForegroundImportDecision.UnclosedBackup : ForegroundImportDecision.InvalidInterval, []);
            var app = r.AppId is { } id ? appsById.GetValueOrDefault(id) : null;
            if (period is not null && Usable(r, observedAt) && !period.Includes(r.Start, r.End))
            {
                var boundary = new ForegroundImportRow(r.Id, ForegroundImportDecision.PeriodBoundary, []);
                return new ForegroundPreviewRow(app?.Process ?? "-", r.Start, r.End, boundary, boundary);
            }
            var edge = edgePlan.GetValueOrDefault(r.Id, invalid);
            var whole = defaultPlan.GetValueOrDefault(r.Id, invalid);
            var key = r.AppId is { } appId ? keys.GetValueOrDefault(appId) : null;
            if (IsObservation(r, observedAt))
                whole = edge = PlanObservation(r, key);
            if (edge.Decision == ForegroundImportDecision.AddEdges
                && (r.Duration != ElapsedMs(r.Start!.Value, r.End!.Value) || r.Last < r.End
                    || edge.Segments.Any(s => ElapsedMs(s.Start, s.End) == 0)))
                edge = new(r.Id, ForegroundImportDecision.AmbiguousDuration, []);
            return new ForegroundPreviewRow(app?.Process ?? "-", r.Start, r.End, CheckCurrentPoints(whole), CheckCurrentPoints(edge))
            {
                Payload = app is not null && Target(app, r.Duration, r.Last) is { } target
                    ? target with { EndUnconfirmed = r.EndUnconfirmed } : null,
                EndUnconfirmed = r.EndUnconfirmed,
                AppMatchIssue = app is null ? ForegroundAppMatchIssue.MissingBackupApp
                    : matchIssues.TryGetValue(app.Id, out var issue) ? issue : null
            };

            ForegroundImportRow CheckCurrentPoints(ForegroundImportRow plan) =>
                plan.Decision != ForegroundImportDecision.AddObservation && plan.Segments.Any(segment =>
                    currentPointIndex.Overlap(new(r.Id, key, segment.Start, segment.End)).Any(point => point.AppKey != key))
                    ? new(r.Id, ForegroundImportDecision.DifferentAppOverlap, []) : plan;

            ForegroundImportRow PlanObservation(Session row, string? appKey)
            {
                var at = row.Start!.Value;
                var query = AsPointQuery(new(row.Id, appKey, at, at));
                var decision = appKey is null ? ForegroundImportDecision.UnresolvedApp
                    : currentIndex.Overlap(query).Concat(currentPointIndex.Overlap(query)).Any() ? ForegroundImportDecision.CurrentObservationExists
                    : backupIndex.Overlap(query).Any(other => other.AppKey != appKey)
                        || backupPoints[at].Any(other => other.AppId != row.AppId) ? ForegroundImportDecision.OverlappingBackupRows
                    : backupPoints[at].First().Id != row.Id ? ForegroundImportDecision.OverlappingBackupRows
                    : ForegroundImportDecision.AddObservation;
                return new(row.Id, decision, decision == ForegroundImportDecision.AddObservation ? [new(at, at)] : []);
            }
        }).ToArray()));
        if (!includeIdle && !includeProcess && !includeRecorder) return preview;
        var targets = backupApps.ToDictionary(app => app.Id, app => (app.Process, Target(app)));
        if (includeIdle) try
        {
            var backupOccupied = rows.Where(row => row.Start is { } start && start < observedAt)
                .Select(row => new ForegroundImportRecord(row.Id, "foreground", row.Start!.Value,
                    row.End is { } end && end >= row.Start ? end : observedAt));
            var currentIdle = CurrentFirstIdlePreview.ReadCurrent(current, currentTransaction, observedAt, period);
            var idleRows = CurrentFirstIdlePreview.Analyze(backup, currentIdle, baseline, backupOccupied, targets, observedAt, period);
            var observations = rows.Where(row => IsObservation(row, observedAt))
                .Select(row => AsPointQuery(new(row.Id, "foreground", row.Start!.Value, row.Start.Value)));
            var overlapsIdle = CurrentFirstForegroundImport.Analyze(currentIdle, candidates.Select(row => row with { AppKey = "foreground" }))
                .Where(row => row.Decision == ForegroundImportDecision.DifferentAppOverlap).Select(row => row.BackupId).ToHashSet();
            var idleIndex = new CurrentFirstForegroundImport.IntervalIndex(currentIdle.Where(row => row.Start < row.End));
            overlapsIdle.UnionWith(observations.Where(point => idleIndex.Overlap(point).Any()).Select(point => point.Id));
            ForegroundImportRow ExcludeIdleOverlap(ForegroundImportRow plan) =>
                plan.Segments.Count != 0 && overlapsIdle.Contains(plan.BackupId)
                    ? new(plan.BackupId, ForegroundImportDecision.CurrentIdleOverlap, []) : plan;
            preview = preview with
            {
                IdleRows = idleRows,
                Rows = Array.AsReadOnly(preview.Rows.Select(row => row with
                {
                    Default = ExcludeIdleOverlap(row.Default),
                    WithEdges = ExcludeIdleOverlap(row.WithEdges)
                }).ToArray())
            };
        }
        catch (Exception ex) when (ex is InvalidDataException or SqliteException or InvalidCastException)
        {
            preview = preview with { IdleAnalysisUnavailable = true };
        }
        if (includeProcess) try
        {
            var processTargets = backupApps.ToDictionary(app => app.Id, app => new ProcessAppTarget(app.Process, targets[app.Id].Item2,
                matchIssues.TryGetValue(app.Id, out var issue)
                    ? new(issue, app.Path, currentApps[app.Process].Select(match => match.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
                    : null));
            preview = preview with { ProcessRows = CurrentFirstProcessPreview.Analyze(backup, current, currentTransaction, processTargets, observedAt, period) };
        }
        catch (Exception ex) when (ex is InvalidDataException or SqliteException or InvalidCastException)
        {
            preview = preview with { ProcessAnalysisUnavailable = true };
        }
        if (includeRecorder) try
        {
            preview = preview with { Recorder = CurrentFirstRecorderPreview.Analyze(backup, current, currentTransaction, observedAt, period) };
        }
        catch (Exception ex) when (ex is InvalidDataException or SqliteException or InvalidCastException)
        {
            preview = preview with { RecorderAnalysisUnavailable = true };
        }
        return preview;
    }

    private static ForegroundImportRecord AsPointQuery(ForegroundImportRecord row) =>
        row with { End = row.Start < DateTimeOffset.MaxValue ? row.Start.ToUniversalTime().AddTicks(1) : row.Start };

    private static Session BoundBackupObservation(Session row, DateTimeOffset observedAt) =>
        !row.Invalid && row.End is null && row.Start is { } start && row.Last is { } last && start <= last && last <= observedAt
            ? row with { End = last, Duration = row.Duration ?? ElapsedMs(start, last), EndUnconfirmed = true } : row;

    private static bool IsObservation(Session row, DateTimeOffset observedAt) =>
        !row.Invalid && row.Start is { } start && row.End == start && start <= observedAt
        && row.Duration is null or 0 && (row.Last == start || (row.Last is null && !row.EndUnconfirmed));

    private static bool Usable(Session row, DateTimeOffset observedAt) => !row.Invalid && row.Start < row.End && row.End <= observedAt
        && (row.Duration is null || row.Duration >= 0 && row.Duration <= ElapsedMs(row.Start!.Value, row.End!.Value))
        && (row.Last is null || row.Last >= row.Start && row.Last <= observedAt)
        && (!row.EndUnconfirmed || row.Last == row.End);

    internal static long ElapsedMs(DateTimeOffset start, DateTimeOffset end) => (end - start).Ticks / TimeSpan.TicksPerMillisecond;

    private static bool KnownSamePath(string? a, string? b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b)
        && !KeepLaterRestorePreparation.PathsConflict(a, b);

    private sealed record App(long Id, string Process, string Display, string? Path, long? CategoryId);
    private sealed record Session(long Id, long? AppId, DateTimeOffset? Start, DateTimeOffset? End, DateTimeOffset? Last, long? Duration, bool Invalid, bool EndUnconfirmed);

    private static App[] ReadApps(SqliteConnection connection, SqliteTransaction? transaction = null, bool readCategories = false)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (readCategories)
        {
            command.CommandText = "SELECT 1 FROM pragma_table_info('apps') WHERE name='primary_category_id';";
            readCategories = command.ExecuteScalar() is not null;
        }
        command.CommandText = readCategories
            ? "SELECT id, process_name, display_name, executable_path, primary_category_id FROM apps;"
            : "SELECT id, process_name, display_name, executable_path, NULL FROM apps;";
        using var reader = command.ExecuteReader();
        var apps = new List<App>();
        while (reader.Read()) apps.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetValue(4) as long?));
        return apps.ToArray();
    }

    private static IEnumerable<Session> ReadSessions(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var endUnconfirmed = TimePilotStorage.ColumnExists(connection, "foreground_sessions", "end_unconfirmed", transaction) ? "f.end_unconfirmed" : "0";
        command.CommandText = $"""
            SELECT f.id, a.id, f.started_at, f.ended_at, f.last_observed_at, f.duration_ms, {endUnconfirmed}
            FROM foreground_sessions f LEFT JOIN apps a ON a.id=f.app_id;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var invalid = false;
            var id = reader.GetInt64(0);
            var app = reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1);
            var start = Parse(reader, 2, ref invalid);
            var end = Parse(reader, 3, ref invalid);
            var last = Parse(reader, 4, ref invalid);
            var duration = reader.GetValue(5);
            var flag = reader.GetValue(6);
            yield return new(id, app, start, end, last, duration is long ms ? ms : null,
                invalid || duration is not (long or DBNull) || flag is not (0L or 1L), flag is 1L);
        }
    }

    internal static DateTimeOffset? Parse(SqliteDataReader reader, int column, ref bool invalid)
    {
        if (reader.IsDBNull(column)) return null;
        if (reader.GetValue(column) is string time && (time.EndsWith('Z') || time.LastIndexOf('+') > 9 || time.LastIndexOf('-') > 9)
            && DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return parsed;
        invalid = true;
        return null;
    }

    internal static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA trusted_schema=OFF;";
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }
}
