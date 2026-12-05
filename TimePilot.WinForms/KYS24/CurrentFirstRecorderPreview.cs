using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal enum RecorderImportDecision { AddWhole, Unclosed, Invalid, CurrentOverlap, BackupOverlap, PeriodBoundary }
internal enum RecorderEventImportKind { Native, PointOnly, Paired }

internal sealed record RecorderImportEntry(long BackupId, ForegroundImportSegment Segment, long? Duration, DateTimeOffset? Heartbeat,
    string? ShutdownReason, string? Version);
internal sealed record RecorderEvent(long? Parent, DateTimeOffset? At, string Kind, string? Details,
    RecorderEventImportKind ImportKind);
internal sealed record RecorderPreviewRow(DateTimeOffset? Start, DateTimeOffset? End, RecorderImportDecision Decision,
    int LinkedEvents, RecorderImportEntry? Entry, IReadOnlyList<RecorderEvent> Events);
internal sealed record RecorderPreview(IReadOnlyList<RecorderPreviewRow> Rows, int ExcludedEvents);

internal static class CurrentFirstRecorderPreview
{
    private sealed record Runtime(long Id, DateTimeOffset? Start, DateTimeOffset? End, DateTimeOffset? Heartbeat,
        long? Duration, string? Reason, string? Version, bool Invalid);

    internal static RecorderPreview Analyze(SqliteConnection backup, SqliteConnection current, SqliteTransaction? transaction, DateTimeOffset now,
        BackupImportPeriod? period = null)
    {
        var occupied = ReadRuntimes(current, transaction).Select(row =>
        {
            if (row.Invalid || row.Start is not { } start || start > now || row.End < start || row.End > now)
                throw new InvalidDataException("Current recorder activity has an invalid interval.");
            return new ForegroundImportRecord(row.Id, "recorder", start, row.End ?? now);
        }).Where(row => period is null || period.Intersects(row.Start, row.End));
        var rows = ReadRuntimes(backup).Where(row => period is null || period.Intersects(row.Start, row.End))
            .OrderBy(row => row.Start).ThenBy(row => row.Id).ToArray();
        var events = ReadEvents(backup).OrderBy(item => item.At).ToArray();
        var byParent = events.ToLookup(item => item.Parent);
        var currentEvents = ReadEvents(current, transaction).ToArray();
        var currentKeys = currentEvents.Select(EventKey).ToHashSet();
        var currentStates = currentEvents.Where(item => item.ImportKind == RecorderEventImportKind.Native && item.At.HasValue)
            .OrderBy(item => item.At).ToArray();
        var lockStates = StateChanges(sleep: false);
        var sleepStates = StateChanges(sleep: true);
        var backupKeys = new HashSet<(DateTimeOffset?, string)>();
        var plan = CurrentFirstForegroundImport.Analyze(occupied, rows.Where(Valid)
            .Select(row => new ForegroundImportRecord(row.Id, "recorder", row.Start!.Value, row.End!.Value))).ToDictionary(row => row.BackupId);
        var results = Array.AsReadOnly(rows.Select(row =>
        {
            var linked = byParent[row.Id].ToArray();
            var start = row.Start.GetValueOrDefault();
            var end = row.End.GetValueOrDefault();
            var decision = row.End is null && !row.Invalid && row.Start is not null ? RecorderImportDecision.Unclosed
                : !Valid(row) ? RecorderImportDecision.Invalid
                : period is not null && !period.Includes(row.Start, row.End)
                    ? RecorderImportDecision.PeriodBoundary
                : plan[row.Id].Decision == ForegroundImportDecision.OverlappingBackupRows ? RecorderImportDecision.BackupOverlap
                : plan[row.Id].Decision != ForegroundImportDecision.AddWhole ? RecorderImportDecision.CurrentOverlap
                : RecorderImportDecision.AddWhole;
            return new RecorderPreviewRow(row.Start, row.End, decision, linked.Length,
                decision == RecorderImportDecision.AddWhole
                    ? new(row.Id, new(start, end), row.Duration, row.Heartbeat, row.Reason, row.Version) : null,
                decision == RecorderImportDecision.AddWhole ? SelectEvents(linked, start, end) : []);
        }).ToArray());
        var scopedEvents = period is null ? events.Length : events.Count(item => period.IncludesEvent(item.At));
        return new(results, scopedEvents - results.Sum(row => row.Events.Count));

        IReadOnlyList<RecorderEvent> SelectEvents(RecorderEvent[] linked, DateTimeOffset start, DateTimeOffset end)
        {
            var accepted = new List<RecorderEvent>(linked.Length);
            var starts = new Dictionary<bool, int>();
            foreach (var item in linked)
            {
                if (item.At is not { } at || at < start || at > end || (period is not null && !period.IncludesEvent(at))
                    || string.IsNullOrWhiteSpace(item.Kind)) continue;
                var kind = item.Kind.ToLowerInvariant();
                var sleep = kind is "suspend" or "resume";
                var key = EventKey(item);
                var duplicate = backupKeys.Contains(key);
                var keep = !currentKeys.Contains(key) && !backupKeys.Contains(key)
                    && (!(kind is "lock" or "unlock" or "suspend" or "resume")
                        || Array.BinarySearch((sleep ? sleepStates : lockStates).Times, at) < 0);
                var index = keep ? accepted.Count : -1;
                if (keep)
                {
                    backupKeys.Add(key);
                    accepted.Add(item with { ImportKind = RecorderEventImportKind.PointOnly });
                }
                switch (kind)
                {
                    case "lock":
                    case "suspend":
                        // A duplicate notification must not discard the first accepted start.
                        if (!duplicate)
                            starts[sleep] = item.ImportKind == RecorderEventImportKind.PointOnly ? -1 : index;
                        break;
                    case "unlock":
                    case "resume":
                        if (duplicate) break;
                        if (starts.Remove(sleep, out var opening) && opening >= 0 && index >= 0
                            && item.ImportKind != RecorderEventImportKind.PointOnly
                            && accepted[opening].At < at && !StateOccupied(accepted[opening].At!.Value, at, sleep))
                        {
                            accepted[opening] = accepted[opening] with { ImportKind = RecorderEventImportKind.Paired };
                            accepted[index] = accepted[index] with { ImportKind = RecorderEventImportKind.Paired };
                        }
                        break;
                    case "logon":
                        starts.Remove(false);
                        break;
                    case "logoff":
                    case "system-shutdown":
                    case "timepilot-exit":
                        starts.Clear();
                        break;
                }
            }
            return accepted.AsReadOnly();
        }

        bool StateOccupied(DateTimeOffset start, DateTimeOffset end, bool sleep)
        {
            var (times, opens) = sleep ? sleepStates : lockStates;
            var index = Array.BinarySearch(times, start);
            if (index >= 0) return true;
            index = ~index;
            return (index > 0 && opens[index - 1]) || (index < times.Length && times[index] <= end);
        }

        (DateTimeOffset[] Times, bool[] Opens) StateChanges(bool sleep)
        {
            var items = currentStates.Where(item => AffectsState(item.Kind, sleep)).ToArray();
            return (items.Select(item => item.At!.Value).ToArray(),
                items.Select(item => item.Kind.Equals(sleep ? "suspend" : "lock", StringComparison.OrdinalIgnoreCase)).ToArray());
        }

        bool Valid(Runtime row) => !row.Invalid && row.Start is { } start && row.End is { } end && start < end && end <= now
            && !string.Equals(row.Reason, "running", StringComparison.OrdinalIgnoreCase)
            && (row.Heartbeat is null || row.Heartbeat >= start && row.Heartbeat <= end)
            && (row.Duration is null || row.Duration == CurrentFirstForegroundPreview.ElapsedMs(start, end));
    }

    private static (DateTimeOffset?, string) EventKey(RecorderEvent item) => (item.At, item.Kind.ToLowerInvariant());

    private static bool AffectsState(string kind, bool sleep) => kind.ToLowerInvariant() is "logoff" or "system-shutdown"
        || (sleep ? kind.ToLowerInvariant() is "suspend" or "resume" : kind.ToLowerInvariant() is "lock" or "unlock" or "logon");

    private static IEnumerable<Runtime> ReadRuntimes(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id,started_at,ended_at,last_heartbeat_at,duration_ms,shutdown_reason,app_version FROM app_runtime_sessions;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var invalid = false;
            var start = CurrentFirstForegroundPreview.Parse(reader, 1, ref invalid);
            var end = CurrentFirstForegroundPreview.Parse(reader, 2, ref invalid);
            var heartbeat = CurrentFirstForegroundPreview.Parse(reader, 3, ref invalid);
            var duration = reader.GetValue(4);
            yield return new(reader.GetInt64(0), start, end, heartbeat, duration as long?, reader.GetValue(5) as string,
                reader.GetValue(6) as string, invalid || duration is not (long or DBNull));
        }
    }

    private static IEnumerable<RecorderEvent> ReadEvents(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var imported = TimePilotStorage.ColumnExists(connection, "system_events", "imported", transaction) ? "imported" : "0";
        command.CommandText = $"SELECT app_runtime_session_id, occurred_at, event_type, details, {imported} FROM system_events ORDER BY id;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var invalid = false;
            var at = CurrentFirstForegroundPreview.Parse(reader, 1, ref invalid);
            yield return new(reader.GetValue(0) as long?, at, reader.GetString(2), reader.GetValue(3) as string,
                (RecorderEventImportKind)reader.GetInt64(4));
        }
    }

    internal static void Append(SqliteConnection current, SqliteTransaction transaction, IEnumerable<RecorderPreviewRow> rows)
    {
        TimePilotStorage.EnsureImportedSystemEventsColumn(current, transaction);
        foreach (var row in rows)
        {
            var entry = row.Entry!;
            using var runtime = current.CreateCommand();
            runtime.Transaction = transaction;
            // A backup's boot estimate is not evidence of uptime on the current PC.
            runtime.CommandText = """
                INSERT INTO app_runtime_sessions(started_at,ended_at,duration_ms,last_heartbeat_at,shutdown_reason,app_version)
                VALUES($start,$end,$duration,$heartbeat,$reason,$version) RETURNING id;
                """;
            runtime.Parameters.AddWithValue("$start", CurrentFirstForegroundStaging.Format(entry.Segment.Start));
            runtime.Parameters.AddWithValue("$end", CurrentFirstForegroundStaging.Format(entry.Segment.End));
            runtime.Parameters.AddWithValue("$duration", (object?)entry.Duration ?? DBNull.Value);
            runtime.Parameters.AddWithValue("$heartbeat", entry.Heartbeat is { } heartbeat ? CurrentFirstForegroundStaging.Format(heartbeat) : DBNull.Value);
            runtime.Parameters.AddWithValue("$reason", (object?)entry.ShutdownReason ?? DBNull.Value);
            runtime.Parameters.AddWithValue("$version", (object?)entry.Version ?? DBNull.Value);
            var parent = (long)runtime.ExecuteScalar()!;
            foreach (var item in row.Events)
            {
                using var command = current.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO system_events(app_runtime_session_id,occurred_at,event_type,details,imported)
                    VALUES($parent,$at,$kind,$details,$imported);
                    """;
                command.Parameters.AddWithValue("$parent", parent);
                command.Parameters.AddWithValue("$at", CurrentFirstForegroundStaging.Format(item.At!.Value));
                command.Parameters.AddWithValue("$kind", item.Kind);
                command.Parameters.AddWithValue("$details", (object?)item.Details ?? DBNull.Value);
                command.Parameters.AddWithValue("$imported", (int)item.ImportKind);
                command.ExecuteNonQuery();
            }
        }
    }
}
