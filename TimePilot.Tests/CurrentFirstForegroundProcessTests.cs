using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundProcessTests
{
    [Fact]
    public void ProcessImportPreservesConcurrencyAndSingleObservationsWithoutReimportingDuplicates()
    {
        using var f = new CategoryImportFixture();
        var incoming = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        var current = f.AddApp(f.Target, "current-app", @"C:\current.exe");
        var mismatch = f.AddApp(f.Source, "current-app", @"D:\different.exe");
        var matched = f.AddApp(f.Source, "shared-app", @"C:\shared.exe");
        var matchedCurrent = f.AddApp(f.Target, "shared-app", @"C:\shared.exe");
        f.Execute(f.SourceDb, "DELETE FROM foreground_sessions;");
        AddProcess(f, f.SourceDb, incoming, 11, "09:00", "09:20");
        AddProcess(f, f.SourceDb, incoming, 12, "09:10", "09:20");
        AddProcess(f, f.SourceDb, incoming, 11, "10:00", "10:20");
        AddProcess(f, f.SourceDb, incoming, 11, "10:10", "10:30");
        AddProcess(f, f.SourceDb, incoming, 13, "11:10", "11:15");
        AddProcess(f, f.SourceDb, incoming, 14, "12:00", null);
        AddProcess(f, f.SourceDb, mismatch, 15, "13:00", "13:15");
        AddProcess(f, f.SourceDb, incoming, (long)int.MaxValue + 1, "13:30", "13:45");
        AddProcess(f, f.SourceDb, incoming, 16, "14:30", "14:45");
        AddProcess(f, f.SourceDb, incoming, 100, "15:00", "15:10");
        AddProcess(f, f.SourceDb, matched, 100, "15:00", "15:20");
        AddProcess(f, f.SourceDb, matched, 100, "15:05", "15:15");
        AddProcess(f, f.SourceDb, matched, 101, "15:10", "15:10");
        AddProcess(f, f.SourceDb, matched, 100, "16:00", "16:00");
        AddProcess(f, f.SourceDb, matched, 102, "17:00", "16:59");
        AddProcess(f, f.SourceDb, matched, 103, "18:00", "18:05");
        AddProcess(f, f.SourceDb, matched, 104, "19:00", "19:05");
        AddProcess(f, f.SourceDb, matched, 105, "20:00", "20:05");
        AddProcess(f, f.TargetDb, current, 100, "11:00", "11:30");
        AddProcess(f, f.TargetDb, current, 101, "14:00", null);
        AddProcess(f, f.TargetDb, matchedCurrent, 100, "15:01", "15:30");
        AddProcess(f, f.TargetDb, matchedCurrent, 100, "16:00", "16:00");
        AddProcess(f, f.TargetDb, matchedCurrent, 103, "18:00", "18:10");
        AddProcess(f, f.TargetDb, matchedCurrent, 104, "18:50", null);
        AddProcess(f, f.TargetDb, matchedCurrent, 105, "19:55", "20:01");
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeIdle: true, includeProcess: true);
        var evidence = session.Analyze();
        Assert.False(evidence.Preview.ProcessAnalysisUnavailable);
        Assert.Equal(new[]
        {
            ProcessImportDecision.AddWhole, ProcessImportDecision.AddWhole, ProcessImportDecision.BackupIdentityConflict,
            ProcessImportDecision.BackupIdentityConflict, ProcessImportDecision.AddWhole, ProcessImportDecision.AddWhole,
            ProcessImportDecision.UnresolvedApp, ProcessImportDecision.Invalid, ProcessImportDecision.AddWhole,
            ProcessImportDecision.AddWhole, ProcessImportDecision.BackupIdentityConflict, ProcessImportDecision.BackupIdentityConflict,
            ProcessImportDecision.AddWhole, ProcessImportDecision.CurrentDuplicate, ProcessImportDecision.Invalid,
            ProcessImportDecision.CurrentDuplicate, ProcessImportDecision.AddWhole, ProcessImportDecision.CurrentIdentityConflict
        }, evidence.Preview.ProcessRows!.Select(row => row.Decision));
        var originals = OtherRecords(f);
        var zipHash = f.Hash(f.Zip);
        Assert.Equal(new(false, 0, 0, 8), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb, evidence.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(2L, f.Scalar("""
            SELECT count(*) FROM process_runtime_sessions p JOIN apps a ON a.id=p.app_id
            WHERE a.process_name='backup-app' AND p.process_id IN (11,12) AND tracking_scope=1 AND has_main_window=1;
            """));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM process_runtime_sessions WHERE process_id=101 AND ended_at IS NULL;"));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM process_runtime_sessions WHERE process_id=101 AND started_at=ended_at;"));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM process_runtime_sessions WHERE process_id=103 AND ended_at='2026-11-22T18:10:00Z';"));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM process_runtime_sessions WHERE process_id=14 AND started_at=ended_at AND end_unconfirmed=1;"));
        var localDate = DateTimeOffset.Parse("2026-11-22T12:00:00Z").LocalDateTime.Date;
        var incomingId = Assert.IsType<long>(f.Scalar("SELECT id FROM apps WHERE process_name='backup-app';"));
        var point = Assert.Single(f.Target.GetProcessRuntimeSegmentsForDate(incomingId, localDate, f.Now.AddDays(2)),
            row => row.ProcessId == 14);
        Assert.True(point.EndUnconfirmed);
        Assert.Equal(0, point.DurationMs);
        var unresolved = Assert.Single(evidence.Preview.ProcessRows!, row => row.Pid == 15).MatchDetail!;
        Assert.Equal(ForegroundAppMatchIssue.DifferentPath, unresolved.Issue);
        Assert.Equal(@"D:\different.exe", unresolved.BackupPath);
        Assert.Equal(@"C:\current.exe", Assert.Single(unresolved.CurrentPaths));
        var reasons = TimePilot.WinForms.CurrentFirstForegroundPreviewForm.CountProcessExclusions(evidence.Preview.ProcessRows!, en: false);
        Assert.Equal(1, Assert.Single(reasons, row => row.Reason.Contains("경로가 다름")).Count);
        Assert.Equal(10, reasons.Sum(row => row.Count));
        Assert.Equal(originals, OtherRecords(f));
        Assert.Equal(zipHash, f.Hash(f.Zip));
        var refreshed = session.Analyze(refresh: true);
        Assert.Equal(new(false, 0), CurrentFirstForegroundLiveImport.Apply(refreshed.Capture.BackupSnapshot, f.TargetDb, refreshed.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangedProcessPlanOrFailedInsertLeavesForegroundAndIdleUnchanged(bool failInsert)
    {
        using var f = new CategoryImportFixture();
        var incoming = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        var current = failInsert
            ? f.AddApp(f.Target, "current-app", @"C:\current.exe")
            : f.AddApp(f.Target, "backup-app", @"C:\backup.exe");
        AddProcess(f, f.SourceDb, incoming, 11, "09:00", "09:20");
        f.Execute(f.SourceDb, """
            UPDATE foreground_sessions SET started_at='2026-11-22T08:00:00Z', ended_at='2026-11-22T08:10:00Z',
                   last_observed_at='2026-11-22T08:10:00Z';
            INSERT INTO idle_sessions(started_at,ended_at,threshold_ms)
            VALUES('2026-11-22T10:00:00Z','2026-11-22T10:10:00Z',60000);
            """);
        if (failInsert)
        {
            AddProcess(f, f.TargetDb, current, 11, "11:00", "11:30");
            f.Execute(f.TargetDb, "CREATE UNIQUE INDEX test_process_failure ON process_runtime_sessions(process_id);");
        }
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeIdle: true, includeProcess: true);
        var evidence = session.Analyze();
        Assert.Single(evidence.Preview.Rows, row => row.Default.Decision == ForegroundImportDecision.AddWhole);
        Assert.Single(evidence.Preview.IdleRows!, row => row.Decision == IdleImportDecision.AddWhole);
        Assert.Single(evidence.Preview.ProcessRows!, row => row.Decision == ProcessImportDecision.AddWhole);
        if (!failInsert) AddProcess(f, f.TargetDb, current, 11, "09:10", "09:15");
        var before = f.RecordSnapshot();
        var settingsHash = f.Hash(f.Settings);
        ForegroundLiveImportResult Apply() => CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb,
            evidence.Preview, ForegroundOverlapPolicy.SkipOverlaps);
        if (failInsert) Assert.Throws<SqliteException>(Apply);
        else Assert.Equal(new(true, 0), Apply());
        Assert.Equal(before, f.RecordSnapshot());
        Assert.Equal(settingsHash, f.Hash(f.Settings));
        Assert.Equal(failInsert ? 0L : 1L, f.Scalar("SELECT count(*) FROM apps WHERE process_name='backup-app';"));
    }

    [Fact]
    public void SingleObservationsRespectTheSelectedPeriodEnd()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        AddProcess(f, f.SourceDb, app, 11, "09:00", "09:00");
        AddProcess(f, f.SourceDb, app, 12, "10:00", "10:00");
        AddProcess(f, f.SourceDb, app, 13, "09:30", "10:30");
        f.BuildZip();
        var day = new DateTime(2026, 11, 22);
        var period = new BackupImportPeriod(day, day, new DateTimeOffset(day.AddHours(9), TimeSpan.Zero),
            new DateTimeOffset(day.AddHours(10), TimeSpan.Zero));
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeProcess: true);
        var evidence = session.AnalyzePeriod(period);
        Assert.Collection(evidence.Preview.ProcessRows!,
            row => Assert.Equal(ProcessImportDecision.AddWhole, row.Decision),
            row => Assert.Equal(ProcessImportDecision.PeriodBoundary, row.Decision));
    }

    [Fact]
    public void RecorderCoverageProtectsRunningTimeAndImportsOnlyObservedPartsOfGaps()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        f.Execute(f.SourceDb, "DELETE FROM foreground_sessions;");
        f.Execute(f.TargetDb, """
            INSERT INTO app_runtime_sessions(started_at,ended_at) VALUES
                ('2026-11-22T09:00:00Z','2026-11-22T10:00:00Z'),
                ('2026-11-22T11:00:00Z','2026-11-22T12:00:00Z'),
                ('2026-11-22T15:00:00Z',NULL);
            """);
        AddProcess(f, f.SourceDb, app, 11, "09:00", "09:00");
        AddProcess(f, f.SourceDb, app, 12, "10:00", "10:00");
        AddProcess(f, f.SourceDb, app, 13, "08:30", "12:30");
        AddProcess(f, f.SourceDb, app, 14, "09:15", "09:30");
        AddProcess(f, f.SourceDb, app, 15, "15:05", "15:10");
        AddProcess(f, f.SourceDb, app, 16, "09:30", "10:15");
        f.Execute(f.SourceDb, "UPDATE process_runtime_sessions SET last_observed_at='2026-11-22T09:59:00Z' WHERE process_id=16;");
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeProcess: true);
        var evidence = session.Analyze();
        var rows = evidence.Preview.ProcessRows!.ToDictionary(row => row.Pid);
        Assert.Equal(ProcessImportDecision.RecorderRunning, rows[11].Decision);
        Assert.Equal(ProcessImportDecision.AddWhole, rows[12].Decision);
        Assert.Equal(ProcessImportDecision.AddGapSegments, rows[13].Decision);
        Assert.Equal(ProcessImportDecision.RecorderRunning, rows[14].Decision);
        Assert.Equal(ProcessImportDecision.RecorderRunning, rows[15].Decision);
        Assert.Equal(ProcessImportDecision.UnverifiedGap, rows[16].Decision);
        var intervals = rows[13].Entries!.Select(entry => $"{entry.Segment.Start:HH:mm}-{entry.Segment.End:HH:mm}");
        Assert.Equal(["08:30-09:00", "10:00-11:00", "12:00-12:30"], intervals);
        Assert.Equal(new(false, 0, 0, 4), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb,
            evidence.Preview, ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(4L, f.Scalar("SELECT count(*) FROM process_runtime_sessions;"));
        Assert.Equal(3L, f.Scalar("SELECT count(*) FROM app_runtime_sessions;"));
        var refreshed = session.Analyze(refresh: true);
        Assert.All(refreshed.Preview.ProcessRows!, row => Assert.Equal(0, row.CandidateCount));
    }

    [Fact]
    public void OpenBackupUsesOnlyLastObservationAndKeepsUnconfirmedStatusWithLegacySchemas()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        var currentApp = f.AddApp(f.Target, "backup-app", @"C:\backup.exe");
        f.Execute(f.SourceDb, "DELETE FROM foreground_sessions; ALTER TABLE process_runtime_sessions DROP COLUMN end_unconfirmed;");
        f.Execute(f.TargetDb, """
            ALTER TABLE process_runtime_sessions DROP COLUMN end_unconfirmed;
            INSERT INTO app_runtime_sessions(started_at,ended_at) VALUES('2026-11-22T10:00:00Z','2026-11-22T10:10:00Z');
            """);
        AddProcess(f, f.SourceDb, app, 31, "09:50", null);
        f.Execute(f.SourceDb, "UPDATE process_runtime_sessions SET last_observed_at='2026-11-22T10:20:00Z';");
        f.BuildZip();
        var zipHash = f.Hash(f.Zip);
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeProcess: true);
        var evidence = session.Analyze();
        var row = Assert.Single(evidence.Preview.ProcessRows!);
        Assert.True(row.EndUnconfirmed);
        Assert.Equal(ProcessImportDecision.AddGapSegments, row.Decision);
        Assert.Equal(new[] { "09:50-10:00", "10:10-10:20" },
            row.Entries!.Select(entry => $"{entry.Segment.Start:HH:mm}-{entry.Segment.End:HH:mm}"));
        Assert.Equal(new(false, 0, 0, 2), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb,
            evidence.Preview, ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(2L, f.Scalar("SELECT count(*) FROM process_runtime_sessions WHERE end_unconfirmed=1 AND ended_at IS NOT NULL AND duration_ms=600000;"));
        Assert.Equal(zipHash, f.Hash(f.Zip));
        var segments = f.Target.GetProcessRuntimeSegmentsForDate(currentApp, new DateTime(2026, 11, 22), f.Now.AddDays(1));
        Assert.Equal(2, segments.Count);
        Assert.All(segments, segment => Assert.True(segment.EndUnconfirmed && !segment.IsRunning));
        Assert.All(session.Analyze(refresh: true).Preview.ProcessRows!, item => Assert.Equal(ProcessImportDecision.CurrentDuplicate, item.Decision));
    }

    [Fact]
    public void AddingRecorderCoverageAfterPreviewRequiresReviewBeforeProcessImport()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        AddProcess(f, f.SourceDb, app, 11, "09:00", "09:20");
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeProcess: true);
        var evidence = session.Analyze();
        f.Execute(f.TargetDb, """
            INSERT INTO app_runtime_sessions(started_at,ended_at)
            VALUES('2026-11-22T09:10:00Z','2026-11-22T09:15:00Z');
            """);
        Assert.Equal(new(true, 0), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb,
            evidence.Preview, ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(0L, f.Scalar("SELECT count(*) FROM process_runtime_sessions;"));
    }

    private static string[] OtherRecords(CategoryImportFixture fixture) =>
        fixture.RecordSnapshot().Split('\n').Where((_, table) => table != 2).ToArray();

    private static void AddProcess(CategoryImportFixture f, string path, long app, long pid, string start, string? end) =>
        f.Execute(path, $"""
            INSERT INTO process_runtime_sessions(app_id,process_id,started_at,ended_at,first_observed_at,last_observed_at,tracking_scope,has_main_window)
            VALUES({app},{pid},'2026-11-22T{start}:00Z',{(end is null ? "NULL" : $"'2026-11-22T{end}:00Z'")},
                '2026-11-22T{start}:00Z','2026-11-22T{end ?? start}:00Z',1,1);
            """);
}
