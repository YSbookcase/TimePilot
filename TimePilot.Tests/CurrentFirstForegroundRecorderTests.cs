using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundRecorderTests
{
    [Fact]
    public void ClosedRuntimeAndPairedEventsAreRemappedWithoutExtendingBackToBoot()
    {
        using var f = new CategoryImportFixture();
        AddRuntime(f, f.TargetDb, 5, "12:00", "13:00", "11:00");
        AddRuntime(f, f.SourceDb, 1, "09:00", "10:00", "06:00");
        Event(f, f.SourceDb, 1, "09:15", "lock");
        Event(f, f.SourceDb, 1, "09:25", "unlock");
        Event(f, f.SourceDb, 1, "09:35", "suspend");
        Event(f, f.SourceDb, 1, "09:45", "resume");
        Event(f, f.SourceDb, null, "14:00", "snapshot-only");
        Event(f, f.TargetDb, 5, "12:10", "lock");
        Event(f, f.TargetDb, 5, "12:20", "unlock");
        f.BuildZip();
        using var session = Start(f);
        var evidence = session.Analyze();
        var plan = Assert.IsType<RecorderPreview>(evidence.Preview.Recorder);
        Assert.Equal(1, plan.ExcludedEvents);
        Assert.Equal(4, Assert.Single(plan.Rows).Events.Count);
        var now = f.Now.AddDays(1);
        var before = f.Target.GetRuntimeCoverageForPeriod(f.Now, now, now);
        var hash = f.Hash(f.Zip);

        Assert.Equal(new(false, 0, 0, 0, 1, 4), Apply(f, evidence));

        Assert.Equal(4L, f.Scalar("""
            SELECT COUNT(*) FROM system_events e JOIN app_runtime_sessions a ON a.id=e.app_runtime_session_id
            WHERE a.id<>5 AND a.system_booted_at IS NULL AND e.system_booted_at IS NULL;
            """));
        Assert.Equal(2L, f.Scalar("SELECT COUNT(*) FROM system_events WHERE app_runtime_session_id=5;"));
        Assert.Equal(0L, f.Scalar("SELECT COUNT(*) FROM system_events WHERE event_type='snapshot-only';"));
        Assert.Equal(hash, f.Hash(f.Zip));
        var after = f.Target.GetRuntimeCoverageForPeriod(f.Now, now, now);
        Assert.Equal(3600000L, after.WindowsRuntimeMs - before.WindowsRuntimeMs);
        Assert.Equal(2400000L, after.TrackedRuntimeMs - before.TrackedRuntimeMs);
        Assert.Equal(before.MissingRuntimeMs, after.MissingRuntimeMs);
        Assert.Equal(new(false, 0), Apply(f, session.Analyze(refresh: true)));
    }

    [Fact]
    public void AddsValidRuntimeWithoutRequiringEventPairsOrAnEmptyCurrentEventTimeline()
    {
        using var f = new CategoryImportFixture();
        AddRuntime(f, f.SourceDb, 1, "09:00", "10:00");
        Event(f, f.SourceDb, 1, "09:15", "lock");
        AddRuntime(f, f.SourceDb, 2, "10:00", "11:00");
        Event(f, f.SourceDb, null, "10:40", "unlock");
        AddRuntime(f, f.SourceDb, 3, "11:00", "12:00");
        AddRuntime(f, f.SourceDb, 4, "12:00", "13:00");
        AddRuntime(f, f.SourceDb, 5, "13:00", "14:00");
        AddRuntime(f, f.SourceDb, 6, "13:30", "14:00");
        AddRuntime(f, f.SourceDb, 7, "14:00", null);
        AddRuntime(f, f.TargetDb, 5, "11:10", "11:40");
        Event(f, f.TargetDb, 5, "11:20", "suspend");
        Event(f, f.TargetDb, null, "13:00", "resume");
        f.BuildZip();
        using var session = Start(f);
        var evidence = session.Analyze();
        Assert.Equal(new[]
        {
            RecorderImportDecision.AddWhole, RecorderImportDecision.AddWhole, RecorderImportDecision.CurrentOverlap,
            RecorderImportDecision.AddWhole, RecorderImportDecision.BackupOverlap, RecorderImportDecision.BackupOverlap,
            RecorderImportDecision.Unclosed
        }, evidence.Preview.Recorder!.Rows.Select(row => row.Decision));
        Assert.Equal(1, evidence.Preview.Recorder.ExcludedEvents);
        Assert.Equal(RecorderEventImportKind.PointOnly, Assert.Single(evidence.Preview.Recorder.Rows[0].Events).ImportKind);
        Assert.Equal(new(false, 0, 0, 0, 3, 1), Apply(f, evidence));
        Assert.Equal(1L, f.Scalar("SELECT COUNT(*) FROM system_events WHERE event_type='lock' AND imported=1;"));
        var now = f.Now.AddDays(1);
        Assert.Equal(0, f.Target.GetRuntimeCoverageForPeriod(f.Now, now, now).LockExcludedMs);
    }

    [Fact]
    public void LifecycleEventsAndUnpairedEventsSurviveButDoNotChangeCurrentState()
    {
        using var f = new CategoryImportFixture();
        f.Execute(f.SourceDb, "ALTER TABLE system_events DROP COLUMN imported;");
        f.Execute(f.TargetDb, "ALTER TABLE system_events DROP COLUMN imported;");
        AddRuntime(f, f.SourceDb, 1, "09:00", "10:00");
        Event(f, f.SourceDb, 1, "09:00", "timepilot-start");
        Event(f, f.SourceDb, 1, "09:05", "lock");
        Event(f, f.SourceDb, 1, "09:08", "unlock");
        Event(f, f.SourceDb, 1, "09:10", "suspend");
        Event(f, f.SourceDb, 1, "09:20", "power-status-change");
        Event(f, f.SourceDb, 1, "09:30", "resume");
        Event(f, f.SourceDb, 1, "09:40", "system-shutdown");
        Event(f, f.SourceDb, 1, "10:00", "timepilot-exit");
        Event(f, f.SourceDb, 1, "10:01", "lock");
        Event(f, f.TargetDb, null, "08:55", "lock");
        Event(f, f.TargetDb, null, "09:20", "power-status-change");
        Event(f, f.TargetDb, null, "10:15", "unlock");
        var nativeCount = f.Scalar("SELECT COUNT(*) FROM system_events;");
        f.BuildZip();
        using var session = Start(f);
        var evidence = session.Analyze();
        var recorder = evidence.Preview.Recorder!;
        Assert.Equal(2, recorder.ExcludedEvents);
        Assert.Equal(2, Assert.Single(recorder.Rows).Events.Count(item => item.ImportKind == RecorderEventImportKind.Paired));
        Assert.Equal(new(false, 0, 0, 0, 1, 7), Apply(f, evidence));
        Assert.Equal(nativeCount, f.Scalar("SELECT COUNT(*) FROM system_events WHERE imported=0;"));
        Assert.Equal(5L, f.Scalar("SELECT COUNT(*) FROM system_events WHERE imported=1;"));
        var day = new DateTimeOffset(2026, 11, 22, 9, 0, 0, TimeSpan.Zero).LocalDateTime.Date;
        var ranges = f.Target.GetSystemTimelineRangesForDate(day, f.Now.AddDays(1));
        var locked = Assert.Single(ranges, range => range.RangeType == SystemTimelineRangeType.LockSession);
        Assert.Equal(f.Now.AddHours(8).AddMinutes(55), locked.StartedAt);
        Assert.Equal(f.Now.AddHours(10).AddMinutes(15), locked.EndedAt);
        Assert.Single(ranges, range => range.RangeType == SystemTimelineRangeType.SleepEstimate);
        Assert.Equal(new(false, 0), Apply(f, session.Analyze(refresh: true)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EventDriftAndFailedEventInsertLeaveAllRecordTypesUnchanged(bool failInsert)
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        f.Execute(f.SourceDb, """
            UPDATE foreground_sessions SET started_at='2026-11-22T08:00:00+00:00', ended_at='2026-11-22T08:10:00+00:00',
                   last_observed_at='2026-11-22T08:10:00+00:00';
            """);
        AddRuntime(f, f.SourceDb, 1, "09:00", "10:00");
        Event(f, f.SourceDb, 1, "09:15", "lock");
        Event(f, f.SourceDb, 1, "09:25", "unlock");
        if (failInsert)
        {
            Event(f, f.TargetDb, null, "08:15", "lock");
            Event(f, f.TargetDb, null, "08:25", "unlock");
            f.Execute(f.TargetDb, "CREATE UNIQUE INDEX test_event_failure ON system_events(event_type);");
        }
        f.BuildZip();
        using var session = Start(f);
        var evidence = session.Analyze();
        Assert.Single(evidence.Preview.Rows, row => row.Default.Decision == ForegroundImportDecision.AddWhole);
        Assert.Equal(2, Assert.Single(evidence.Preview.Recorder!.Rows).Events.Count);
        if (!failInsert) Event(f, f.TargetDb, null, "09:10", "lock");
        var before = f.RecordSnapshot();

        if (failInsert) Assert.Throws<SqliteException>(() => Apply(f, evidence));
        else Assert.Equal(new(true, 0), Apply(f, evidence));

        Assert.Equal(before, f.RecordSnapshot());
        Assert.Equal(0L, f.Scalar("SELECT COUNT(*) FROM apps WHERE process_name='backup-app';"));
    }

    private static CurrentFirstForegroundPreviewSession Start(CategoryImportFixture fixture) =>
        new(fixture.Zip, fixture.TargetDb, fixture.Settings, includeIdle: true, includeProcess: true, includeRecorder: true);

    private static ForegroundLiveImportResult Apply(CategoryImportFixture fixture, CapturedForegroundPreview evidence) =>
        CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, fixture.TargetDb, evidence.Preview, ForegroundOverlapPolicy.SkipOverlaps);

    private static void AddRuntime(CategoryImportFixture f, string path, int id, string start, string? end, string? boot = null) =>
        f.Execute(path, $"""
            INSERT INTO app_runtime_sessions(id,started_at,ended_at,last_heartbeat_at,system_booted_at,shutdown_reason)
            VALUES({id},{Time(start)},{Time(end)},{Time(end ?? start)},{Time(boot)},'{(end is null ? "running" : "normal")}');
            """);

    private static void Event(CategoryImportFixture f, string path, int? runtime, string at, string kind) =>
        f.Execute(path, $"""
            INSERT INTO system_events(app_runtime_session_id,occurred_at,event_type,system_booted_at)
            VALUES({runtime?.ToString() ?? "NULL"},{Time(at)},'{kind}',{Time("06:00")});
            """);

    private static string Time(string? value) => value is null ? "NULL" : $"'2026-11-22T{value}:00+00:00'";
}
