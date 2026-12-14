using System.IO.Compression;
using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundSafetyBackupTests
{
    [Theory]
    [InlineData("delete")]
    [InlineData("wal")]
    public void SafetyZipContainsTheLastCommittedRecordsAndSettingsBeforeAnyInsert(string journal)
    {
        using var f = new CategoryImportFixture();
        f.Execute(f.TargetDb, $"PRAGMA journal_mode={journal};");
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddHours(9));
        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        f.Target.RecordSystemEvent("after-preview", f.Now.AddHours(13), f.Now, "synthetic");
        File.WriteAllText(f.Settings, """{"UiLanguage":0,"localTestValue":42}""");
        var logs = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(f.TargetDb)!, "logs"));
        File.WriteAllText(Path.Combine(logs.FullName, "synthetic.log"), "log not needed for restore");
        var settingsHash = f.Hash(f.Settings);
        var folder = Path.Combine(f.Root, "before-import");

        var result = Apply(f, approved, folder);

        Assert.Equal(new(false, 2, 1, 1, 1, 4, result.SafetyBackupPath), result);
        var zip = Assert.Single(Directory.GetFiles(folder));
        Assert.Equal(zip, result.SafetyBackupPath);
        using (var archive = ZipFile.OpenRead(zip))
        {
            Assert.DoesNotContain(archive.Entries, entry => entry.FullName.StartsWith("logs/", StringComparison.Ordinal));
        }
        var restoreDirectory = Path.Combine(f.Root, "recovered");
        var service = new DataBackupService(restoreDirectory);
        var plan = service.InspectBackup(zip);
        Assert.True(plan.HasSettings);
        Assert.Equal(new[] { "timepilot.db", "settings.json" }, service.RestoreBackup(zip).RestoredFiles);
        Assert.Equal("""{"UiLanguage":0,"localTestValue":42}""", File.ReadAllText(Path.Combine(restoreDirectory, "settings.json")));
        using var restored = new TimePilotStorage(Path.Combine(restoreDirectory, "timepilot.db"));
        Assert.Contains(restored.GetSystemTimelineEventsForDate(f.Now.AddHours(13).LocalDateTime.Date, f.Now.AddDays(1)),
            item => item.EventType == "after-preview");
        Assert.Equal(0, plan.BackupCounts.ForegroundSessions);
        Assert.Equal(2L, f.Scalar("SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(settingsHash, f.Hash(f.Settings));
        var replay = session.Analyze(refresh: true);
        Assert.Equal(new(false, 0), Apply(f, replay, folder));
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public void UnsavedCurrentSettingsDoNotBlockImportOrCreateASettingsFile()
    {
        using var f = new CategoryImportFixture();
        File.Delete(f.Settings);
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddHours(9));
        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        Assert.Equal("{}", File.ReadAllText(approved.Capture.SettingsSnapshot));

        var result = Apply(f, approved, Path.Combine(f.Root, "before-import"));

        Assert.Equal(2, result.AddedIntervals);
        Assert.False(File.Exists(f.Settings));
        var restoreDirectory = Path.Combine(f.Root, "recovered-defaults");
        var service = new DataBackupService(restoreDirectory);
        Assert.False(service.InspectBackup(result.SafetyBackupPath!).HasSettings);
        Assert.Equal(new[] { "timepilot.db" }, service.RestoreBackup(result.SafetyBackupPath!).RestoredFiles);
        Assert.False(File.Exists(Path.Combine(restoreDirectory, "settings.json")));
    }

    [Fact]
    public void BackupFailureOrStaleApprovalDoesNotApplyChanges()
    {
        using var f = new CategoryImportFixture();
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddHours(9));
        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        var blocked = Path.Combine(f.Root, "not-a-directory");
        File.WriteAllText(blocked, "leave this file alone");
        var before = f.RecordSnapshot();
        var beforeHash = f.Hash(f.TargetDb);
        Assert.Null(Assert.Throws<ForegroundImportBackupException>(() =>
            CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb, approved.Preview,
                ForegroundOverlapPolicy.SkipOverlaps, requireSafetyBackup: true)).BackupPath);
        Assert.Equal(beforeHash, f.Hash(f.TargetDb));
        Assert.Null(Assert.Throws<ForegroundImportBackupException>(() => Apply(f, approved, blocked)).BackupPath);
        Assert.Equal(before, f.RecordSnapshot());
        Assert.Equal("leave this file alone", File.ReadAllText(blocked));

        f.Target.BeginRuntimeSession(f.Now.AddHours(9), f.Now.AddHours(8), "current");
        var folder = Path.Combine(f.Root, "unused");
        before = f.RecordSnapshot();
        Assert.Equal(new(true, 0), Apply(f, approved, folder));
        Assert.Equal(before, f.RecordSnapshot());
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void ApplyErrorRollsBackButKeepsTheCompletedSafetyZip()
    {
        using var f = new CategoryImportFixture();
        f.Execute(f.TargetDb, "CREATE UNIQUE INDEX test_fg_failure ON foreground_sessions(duration_ms);");
        CombinedImportScenario.CreateBackup(f, f.Zip, f.Now.AddHours(9));
        using var session = CombinedImportScenario.Preview(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        var before = f.RecordSnapshot();
        var folder = Path.Combine(f.Root, "before-import");
        var failure = Assert.Throws<ForegroundImportBackupException>(() => Apply(f, approved, folder));
        Assert.IsType<SqliteException>(failure.InnerException);
        Assert.Equal(Assert.Single(Directory.GetFiles(folder)), failure.BackupPath);
        Assert.Equal(before, f.RecordSnapshot());
        Assert.Equal(0L, f.Scalar("SELECT COUNT(*) FROM apps;"));
    }

    private static ForegroundLiveImportResult Apply(CategoryImportFixture f, CapturedForegroundPreview approved, string folder) =>
        CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb, approved.Preview,
            ForegroundOverlapPolicy.SkipOverlaps, folder, requireSafetyBackup: true);
}
