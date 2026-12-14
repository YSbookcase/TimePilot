using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundIntegrationTests
{
    [Fact]
    public void ScopedFullPreviewDoesNotModifyItsInputs()
    {
        using var f = new CategoryImportFixture();
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddHours(9));
        var paths = new[] { f.Zip, f.TargetDb, f.Settings };
        var hashes = paths.Select(f.Hash).ToArray();
        using (var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings))
        {
            var period = BackupImportPeriod.FromDates(f.Now.Date, f.Now.Date, TimeZoneInfo.Utc);
            var preview = session.AnalyzePeriod(period).Preview;
            Assert.Equal(period, preview.Binding!.Period);
            Assert.NotEmpty(preview.Rows);
            Assert.NotEmpty(preview.IdleRows!);
            Assert.NotEmpty(preview.ProcessRows!);
            Assert.NotEmpty(preview.Recorder!.Rows);
            Assert.NotNull(session.AnalyzePeriod(null, refresh: true).Preview.Recorder);
        }
        Assert.Equal(hashes, paths.Select(f.Hash));
    }

    [Fact]
    public void SpecifiedDayLimitsAllRecordTypesAndDoesNotClipCrossingSessions()
    {
        using var f = new CategoryImportFixture();
        var crossing = f.AddApp(f.Source, "crossing-app", @"C:\Crossing.exe");
        f.Execute(f.SourceDb, $"""
            UPDATE foreground_sessions SET started_at='2026-11-21T23:50:00+00:00', ended_at='2026-11-22T00:10:00+00:00',
                last_observed_at='2026-11-22T00:10:00+00:00', duration_ms=1200000 WHERE app_id={crossing};
            """);
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddHours(9));
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddDays(1).AddHours(9));
        var period = BackupImportPeriod.FromDates(f.Now.Date, f.Now.Date, TimeZoneInfo.Utc);
        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var approved = session.AnalyzePeriod(period);
        Assert.Same(approved, session.Analyze());
        Assert.Equal(period, approved.Preview.Binding!.Period);
        var boundary = Assert.Single(approved.Preview.Rows, row => row.App == "crossing-app");
        Assert.Equal(ForegroundImportDecision.PeriodBoundary, boundary.Default.Decision);
        Assert.Empty(boundary.WithEdges.Segments);
        Assert.All(approved.Preview.Rows.Where(row => row.App != "crossing-app"), row => Assert.True(period.Includes(row.Start, row.End)));
        Assert.Single(approved.Preview.IdleRows!);
        Assert.Single(approved.Preview.ProcessRows!);
        Assert.Equal(4, Assert.Single(approved.Preview.Recorder!.Rows).Events.Count);

        var result = CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb, approved.Preview,
            ForegroundOverlapPolicy.KeepSameAppEdges);
        Assert.Equal(new(false, 2, 1, 1, 1, 4), result);
        Assert.Equal(0L, f.Scalar("SELECT count(*) FROM apps WHERE process_name='crossing-app';"));
        var replay = session.Analyze(refresh: true);
        Assert.Equal(period, replay.Preview.Binding!.Period);
        Assert.Equal(new(false, 0), CurrentFirstForegroundLiveImport.Apply(replay.Capture.BackupSnapshot, f.TargetDb, replay.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));

        var all = session.AnalyzePeriod(null);
        Assert.Null(all.Preview.Binding!.Period);
        Assert.Contains(all.Preview.Rows, row => row.Start >= period.EndExclusive);
    }

    [Fact]
    public void DateRangeUsesLocalDayBoundsAndTreatsTheNextMidnightAsExclusiveForEvents()
    {
        var date = new DateTime(2026, 12, 2);
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC+9", TimeSpan.FromHours(9), "UTC+9", "UTC+9");
        var period = BackupImportPeriod.FromDates(date, date, zone);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero), period.Start);
        Assert.True(period.Includes(period.Start, period.EndExclusive));
        Assert.False(period.Intersects(period.Start.AddHours(-1), period.Start));
        Assert.True(period.Intersects(period.Start.AddTicks(-1), period.Start.AddTicks(1)));
        Assert.False(period.IncludesEvent(period.EndExclusive));
    }

    [Theory]
    [InlineData("same")]
    [InlineData("different")]
    [InlineData("missing-current")]
    [InlineData("missing-backup")]
    public void FullBackupCanBeAppliedOnceWithoutReplacingCurrentHistory(string appPath)
    {
        using var f = new CategoryImportFixture();
        var start = f.Now.AddHours(9);
        var boot = start.AddHours(4);
        var nativeEditor = CombinedImportScenario.SharedEditor;
        var currentRuntime = appPath switch
        {
            "different" => nativeEditor with { ExecutablePath = @"D:\OtherPC\Shared.exe" },
            "missing-current" => nativeEditor with { ExecutablePath = null },
            _ => nativeEditor
        };
        var backupEditor = appPath == "missing-backup" ? nativeEditor with { ExecutablePath = null } : nativeEditor;
        var id = f.AddApp(f.Target, currentRuntime.ProcessName, currentRuntime.ExecutablePath);
        f.Execute(f.TargetDb, $"UPDATE apps SET user_alias='current alias' WHERE id={id};");
        f.Target.BeginRuntimeSession(start.AddHours(5), boot, "current");
        f.Target.RecordSystemEvent("lock", start.AddHours(5).AddMinutes(10), boot, null);
        f.Target.RecordSystemEvent("unlock", start.AddHours(5).AddMinutes(20), boot, null);
        f.Target.EndRuntimeSession(start.AddHours(6), "normal");
        File.WriteAllText(f.Settings, """{"UiLanguage":0,"AutomaticBackupEnabled":false,"currentSetting":42}""");
        CombinedImportScenario.CreateBackup(f, f.Zip, start, backupEditor);
        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        var shared = Assert.Single(approved.Preview.Rows, row => row.App == nativeEditor.ProcessName);
        Assert.Equal(appPath == "same" ? ForegroundImportDecision.AddWhole : ForegroundImportDecision.UnresolvedApp, shared.Default.Decision);

        // Simulate recording while the preview was open, including activity still in progress.
        var newer = start.AddHours(8);
        var runningApp = new AppMetadata("still-recording", "Still Recording", @"C:\Synthetic\Running.exe");
        var openSession = f.Target.StartForegroundSession(runningApp, newer);
        f.Target.UpdateForegroundSessionObservation(openSession, runningApp, newer.AddMinutes(1));
        f.Target.BeginRuntimeSession(newer, newer, "current");
        var baseline = f.RecordSnapshot();
        var apps = f.AppIdentitySnapshot();
        var settingsHash = f.Hash(f.Settings);
        var zipHash = f.Hash(f.Zip);
        var dayEnd = f.Now.AddDays(1);
        var before = f.Target.GetRuntimeCoverageForPeriod(f.Now, dayEnd, dayEnd);
        var backupFolder = Path.Combine(f.Root, "before-shared-import");
        var result = CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb,
            approved.Preview, ForegroundOverlapPolicy.SkipOverlaps, backupFolder, requireSafetyBackup: true);

        var safetyZip = Assert.Single(Directory.GetFiles(backupFolder, "*.zip"));
        Assert.Equal(new(false, appPath == "same" ? 2 : 1, 1, 1, 1, 4, safetyZip), result);
        AssertStoredRowsUnchanged(baseline, f.RecordSnapshot());
        AssertStoredRowsUnchanged(apps, f.AppIdentitySnapshot());
        Assert.Equal(zipHash, f.Hash(f.Zip));
        Assert.Equal(settingsHash, f.Hash(f.Settings));
        Assert.Equal("current alias", f.Scalar($"SELECT user_alias FROM apps WHERE id={id};"));
        Assert.Equal(1L, f.Scalar("""
            SELECT COUNT(*) FROM apps a JOIN foreground_sessions f ON f.app_id=a.id
            JOIN idle_sessions i ON i.foreground_app_id=a.id JOIN process_runtime_sessions p ON p.app_id=a.id
            WHERE a.process_name='combined-test-editor';
            """));
        Assert.Equal(4L, f.Scalar("""
            SELECT COUNT(*) FROM system_events e JOIN app_runtime_sessions r ON e.app_runtime_session_id=r.id
            WHERE r.app_version='combined-fixture' AND r.system_booted_at IS NULL;
            """));

        f.Target.UpdateForegroundSessionObservation(openSession, runningApp, newer.AddMinutes(5));
        f.Target.EndForegroundSession(openSession, newer.AddMinutes(5));
        Assert.Equal(300000L, f.Scalar($"SELECT duration_ms FROM foreground_sessions WHERE id={openSession};"));
        using var reopened = new TimePilotStorage(f.TargetDb);
        var after = reopened.GetRuntimeCoverageForPeriod(f.Now, dayEnd, dayEnd);
        Assert.Equal(3600000L, after.WindowsRuntimeMs - before.WindowsRuntimeMs);
        Assert.Equal(2400000L, after.TrackedRuntimeMs - before.TrackedRuntimeMs);
        Assert.Equal(600000L, after.SleepExcludedMs - before.SleepExcludedMs);
        Assert.Equal(600000L, after.LockExcludedMs - before.LockExcludedMs);
        Assert.Equal(before.MissingRuntimeMs, after.MissingRuntimeMs);
        var updated = session.Analyze(refresh: true);
        var dbHash = f.Hash(f.TargetDb);
        Assert.Equal(new(false, 0), CurrentFirstForegroundLiveImport.Apply(updated.Capture.BackupSnapshot, f.TargetDb,
            updated.Preview, ForegroundOverlapPolicy.SkipOverlaps, backupFolder, requireSafetyBackup: true));
        Assert.Equal(dbHash, f.Hash(f.TargetDb));
        Assert.Equal(safetyZip, Assert.Single(Directory.GetFiles(backupFolder, "*.zip")));
    }

    [Fact]
    public void BackupWithoutProcessObservationColumnsCanBeRestoredButCannotBeMerged()
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "legacy-editor", @"C:\Legacy\editor.exe");
        f.Execute(f.SourceDb, "ALTER TABLE process_runtime_sessions DROP COLUMN tracking_scope;");
        f.BuildZip();
        var restoreDirectory = Path.Combine(f.Root, "legacy-full-restore");
        var restore = new DataBackupService(restoreDirectory);
        Assert.True(restore.InspectBackup(f.Zip).HasDatabase);
        Assert.Contains("timepilot.db", restore.RestoreBackup(f.Zip).RestoredFiles);

        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var evidence = session.Analyze();
        Assert.True(evidence.Preview.ProcessAnalysisUnavailable);
        var before = f.RecordSnapshot();
        var folder = Path.Combine(f.Root, "before-import");
        Assert.Throws<InvalidDataException>(() => CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot,
            f.TargetDb, evidence.Preview, ForegroundOverlapPolicy.SkipOverlaps, folder));
        Assert.Equal(before, f.RecordSnapshot());
        Assert.False(Directory.Exists(folder));
    }

    private static void AssertStoredRowsUnchanged(string before, string after)
    {
        var originals = before.Split('\n');
        var updated = after.Split('\n');
        Assert.Equal(originals.Length, updated.Length);
        for (var i = 0; i < originals.Length; i++)
        {
            using var left = JsonDocument.Parse(originals[i]);
            using var right = JsonDocument.Parse(updated[i]);
            Assert.Equal(left.RootElement.EnumerateArray().Select(row => row.GetRawText()),
                right.RootElement.EnumerateArray().Take(left.RootElement.GetArrayLength()).Select(row => row.GetRawText()));
        }
    }
}

internal static class CombinedImportScenario
{
    internal static AppMetadata SharedEditor { get; } = new("combined-shared-editor", "Shared Editor", @"C:\Synthetic\Shared.exe");

    internal static void CreateBackup(CategoryImportFixture fixture, string zip, DateTimeOffset at, AppMetadata? sharedEditor = null)
    {
        var storage = fixture.Source;
        var editor = new AppMetadata("combined-test-editor", "Integration Test Editor", @"C:\Synthetic\Editor.exe");
        var scope = ProcessRuntimeTrackingScope.UserProcesses;
        var boot = at.AddHours(-2);
        storage.BeginRuntimeSession(at, boot, "combined-fixture");
        SaveForeground(editor, 0, 5);
        SaveForeground(sharedEditor ?? SharedEditor, 5, 10);
        var idle = storage.StartIdleSession(at.AddMinutes(10), 60000, editor);
        storage.EndIdleSession(idle, at.AddMinutes(15));
        var process = storage.StartProcessRuntimeSession(editor, 657, scope, true, true, at);
        storage.UpdateProcessRuntimeSession(process, editor, scope, true, true, at.AddMinutes(20));
        storage.EndProcessRuntimeSession(process, at.AddMinutes(20));
        storage.RecordSystemEvent("lock", at.AddMinutes(20), boot, null);
        storage.RecordSystemEvent("unlock", at.AddMinutes(30), boot, null);
        storage.RecordSystemEvent("suspend", at.AddMinutes(40), boot, null);
        storage.RecordSystemEvent("resume", at.AddMinutes(50), boot, null);
        storage.EndRuntimeSession(at.AddHours(1), "normal");
        SqliteConnection.ClearAllPools();
        new DataBackupService(Path.GetDirectoryName(fixture.SourceDb)!).CreateBackup(zip, at.AddHours(1).AddMinutes(1));

        void SaveForeground(AppMetadata app, int first, int last)
        {
            var row = storage.StartForegroundSession(app, at.AddMinutes(first));
            storage.UpdateForegroundSessionObservation(row, app, at.AddMinutes(last));
            storage.EndForegroundSession(row, at.AddMinutes(last));
        }
    }

    internal static CurrentFirstForegroundPreviewSession Preview(string zip, string database, string settings) =>
        new(zip, database, settings, includeIdle: true, includeProcess: true, includeRecorder: true);
}
