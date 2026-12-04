using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal sealed record ForegroundPreviewRow(string App, DateTimeOffset? Start, DateTimeOffset? End,
    ForegroundImportRow Default, ForegroundImportRow WithEdges);

internal sealed record CurrentFirstForegroundPreview(IReadOnlyList<ForegroundPreviewRow> Rows)
{
    public static CurrentFirstForegroundPreview Analyze(string zip, string currentDb, string currentSettings)
    {
        using var capture = KeepLaterPreparationCapture.Capture(zip, currentDb, currentSettings, DateTimeOffset.UtcNow);
        return Read(capture.BackupSnapshot, capture.CurrentSnapshot, DateTimeOffset.UtcNow);
    }

    internal static CurrentFirstForegroundPreview Read(string backupDb, string currentDb, DateTimeOffset observedAt)
    {
        using var current = Open(currentDb);
        using var backup = Open(backupDb);
        var currentApps = ReadApps(current).ToLookup(a => a.Process, StringComparer.OrdinalIgnoreCase);
        var backupApps = ReadApps(backup);
        var backupNames = backupApps.ToLookup(a => a.Process, StringComparer.OrdinalIgnoreCase);
        var labels = backupApps.ToDictionary(a => a.Id, a => a.Process);
        var keys = new Dictionary<long, string?>();
        foreach (var app in backupApps)
        {
            var matches = currentApps[app.Process];
            var match = matches.Count() == 1 ? matches.First() : null;
            keys[app.Id] = backupNames[app.Process].Count() != 1 ? null
                : !matches.Any() ? $"backup:{app.Id}"
                : match is not null && KnownSamePath(match.Path, app.Path) ? $"current:{match.Id}" : null;
        }

        var baseline = ReadSessions(current).Select(row =>
        {
            if (row.Invalid || row.Start is not { } start || start > observedAt || row.End > observedAt || row.Last > observedAt
                || row.End < start || row.Last < start)
                throw new InvalidDataException("Current foreground data contains an invalid timestamp; preview was not built.");
            var end = row.End ?? row.Last ?? observedAt;
            // The read-only preview cannot establish a missing end. Protect that span without identifying its app.
            return new ForegroundImportRecord(row.Id, row.AppId is { } id && (row.End is not null || row.Last > start) ? $"current:{id}" : null,
                start, row.End is null && end == start ? observedAt : end);
        }).ToArray();
        var rows = ReadSessions(backup).ToArray();
        var candidates = rows.Where(r => Usable(r, observedAt)).Select(r => new ForegroundImportRecord(
            r.Id, r.AppId is { } appId ? keys.GetValueOrDefault(appId) : null, r.Start!.Value, r.End!.Value)).ToArray();
        var defaultPlan = CurrentFirstForegroundImport.Analyze(baseline, candidates).ToDictionary(r => r.BackupId);
        var edgePlan = CurrentFirstForegroundImport.Analyze(baseline, candidates, ForegroundOverlapPolicy.KeepSameAppEdges).ToDictionary(r => r.BackupId);
        return new(Array.AsReadOnly(rows.OrderBy(r => r.Start).ThenBy(r => r.Id).Select(r =>
        {
            var invalid = new ForegroundImportRow(r.Id, r.End is null && !r.Invalid && r.Start.HasValue
                ? ForegroundImportDecision.UnclosedBackup : ForegroundImportDecision.InvalidInterval, []);
            return new ForegroundPreviewRow(r.AppId is { } id ? labels.GetValueOrDefault(id) ?? "-" : "-", r.Start, r.End,
                defaultPlan.GetValueOrDefault(r.Id, invalid), edgePlan.GetValueOrDefault(r.Id, invalid));
        }).ToArray()));
    }

    private static bool Usable(Session row, DateTimeOffset observedAt) => !row.Invalid && row.Start < row.End && row.End <= observedAt;

    private static bool KnownSamePath(string? a, string? b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b)
        && !KeepLaterRestorePreparation.PathsConflict(a, b);

    private sealed record App(long Id, string Process, string? Path);
    private sealed record Session(long Id, long? AppId, DateTimeOffset? Start, DateTimeOffset? End, DateTimeOffset? Last, bool Invalid);

    private static App[] ReadApps(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, process_name, executable_path FROM apps;";
        using var reader = command.ExecuteReader();
        var apps = new List<App>();
        while (reader.Read()) apps.Add(new(reader.GetInt64(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
        return apps.ToArray();
    }

    private static IEnumerable<Session> ReadSessions(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.id, a.id, f.started_at, f.ended_at, f.last_observed_at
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
            yield return new(id, app, start, end, last, invalid);
        }
    }

    private static DateTimeOffset? Parse(SqliteDataReader reader, int column, ref bool invalid)
    {
        if (reader.IsDBNull(column)) return null;
        if (reader.GetValue(column) is string time && (time.EndsWith('Z') || time.LastIndexOf('+') > 9 || time.LastIndexOf('-') > 9)
            && DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return parsed;
        invalid = true;
        return null;
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }
}
