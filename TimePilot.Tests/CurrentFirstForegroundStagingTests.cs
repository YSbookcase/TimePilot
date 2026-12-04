using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundStagingTests
{
    [Fact]
    public void DevelopmentOutputCreatesASeparateUsableDataFolderAndRejectsActiveStorage()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Source, "old-editor", @"C:\editor.exe");
        SetSession(f, f.SourceDb, app, "09:00", "09:15", 900000);
        f.BuildZip();
        var active = Path.GetDirectoryName(f.TargetDb)!;
        File.WriteAllText(f.Settings, "{\"AutomaticBackupEnabled\":true,\"CustomTestValue\":42}");
        var settingsBefore = f.Hash(f.Settings);
        var dbBefore = f.Hash(f.TargetDb);
        using var capture = KeepLaterPreparationCapture.Capture(f.Zip, f.TargetDb, f.Settings, f.Now.AddDays(1));
        var preview = CurrentFirstForegroundPreview.Read(capture.BackupSnapshot, capture.CurrentSnapshot, capture.ObservedAt);
        var protectedPaths = new BackupRemovalPreparation(active);
        Assert.Throws<ArgumentException>(() => CurrentFirstForegroundTestOutput.Create(capture, active, preview,
            ForegroundOverlapPolicy.SkipOverlaps, protectedPaths));
        Assert.Throws<ArgumentException>(() => CurrentFirstForegroundTestOutput.Create(capture, capture.LiveWorkingDirectory, preview,
            ForegroundOverlapPolicy.SkipOverlaps, protectedPaths));
        var result = CurrentFirstForegroundTestOutput.Create(capture, f.Root, preview, ForegroundOverlapPolicy.SkipOverlaps, protectedPaths);
        Assert.Equal(Path.Combine(result.DirectoryPath, "timepilot.db"), result.Database.DatabasePath);
        Assert.Single(result.Database.Imported);
        using var outputSettings = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(result.DirectoryPath, "settings.json")));
        Assert.False(outputSettings.RootElement.GetProperty("AutomaticBackupEnabled").GetBoolean());
        Assert.Equal(42, outputSettings.RootElement.GetProperty("CustomTestValue").GetInt32());
        Assert.Equal(1L, Read(result.Database.DatabasePath, "SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(dbBefore, f.Hash(f.TargetDb));
        Assert.Equal(settingsBefore, f.Hash(f.Settings));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildsASeparateDatabaseWithoutModifyingExistingRowsAndCanBeReplayed(bool edges)
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Target, "baseline-only", @"C:\baseline.exe");
        var currentApp = f.AddApp(f.Target, "editor", @"C:\editor.exe");
        var backupApp = f.AddApp(f.Source, "editor", @"C:\editor.exe");
        var newApp = f.AddApp(f.Source, "backup-only", @"C:\backup.exe");
        Assert.NotEqual(backupApp, currentApp);
        f.Execute(f.TargetDb, $"UPDATE apps SET user_alias='current alias' WHERE id={currentApp};");
        f.Execute(f.SourceDb, $"UPDATE apps SET user_alias='backup alias', primary_category_id=(SELECT MIN(id) FROM app_categories) WHERE id={newApp};");
        SetSession(f, f.SourceDb, backupApp, "10:00", "11:00", 3600000);
        SetSession(f, f.SourceDb, newApp, "12:00", "12:15", 900000);
        SetSession(f, f.TargetDb, currentApp, "10:15", "10:45", 1800000);
        SqliteConnection.ClearAllPools();
        var backupHash = f.Hash(f.SourceDb);
        var currentHash = f.Hash(f.TargetDb);
        var settingsHash = f.Hash(f.Settings);
        const string existing = "SELECT group_concat(id||'/'||app_id||'/'||started_at||'/'||ended_at||'/'||duration_ms) FROM foreground_sessions WHERE id<=2;";
        var originals = Read(f.TargetDb, existing);
        var plan = CurrentFirstForegroundPreview.Read(f.SourceDb, f.TargetDb, f.Now.AddDays(1));
        var policy = edges ? ForegroundOverlapPolicy.KeepSameAppEdges : ForegroundOverlapPolicy.SkipOverlaps;
        var result = CurrentFirstForegroundStaging.Build(f.SourceDb, f.TargetDb, Path.Combine(f.Root, "result.db"), plan, policy);
        Assert.Equal(edges ? 3 : 1, result.Imported.Count);
        Assert.Equal(originals, Read(result.DatabasePath, existing));
        Assert.Equal("current alias", Read(result.DatabasePath, $"SELECT user_alias FROM apps WHERE id={currentApp};"));
        Assert.Equal(1L, Read(result.DatabasePath, "SELECT count(*) FROM apps WHERE process_name='backup-only' AND primary_category_id IS NULL AND user_alias IS NULL;"));
        Assert.Equal(edges ? 1800000L : 0L, Read(result.DatabasePath, $"SELECT coalesce(sum(duration_ms),0) FROM foreground_sessions WHERE app_id={currentApp} AND id>2;"));
        Assert.Equal(backupHash, f.Hash(f.SourceDb));
        Assert.Equal(currentHash, f.Hash(f.TargetDb));
        Assert.Equal(settingsHash, f.Hash(f.Settings));
        Assert.Equal("ok", Read(result.DatabasePath, "PRAGMA integrity_check;"));
        Assert.Null(Read(result.DatabasePath, "PRAGMA foreign_key_check;"));

        var replay = CurrentFirstForegroundPreview.Read(f.SourceDb, result.DatabasePath, f.Now.AddDays(1));
        var second = CurrentFirstForegroundStaging.Build(f.SourceDb, result.DatabasePath, Path.Combine(f.Root, "replay.db"), replay, policy);
        Assert.Empty(second.Imported);
        Assert.Equal(result.Sha256, second.Sha256);
    }

    [Fact]
    public void RefusesStaleApprovalExistingOutputAndOrphanedOutputSidecars()
    {
        using var f = new CategoryImportFixture();
        SqliteConnection.ClearAllPools();
        var path = Path.Combine(f.Root, "result.db");
        var plan = CurrentFirstForegroundPreview.Read(f.SourceDb, f.TargetDb, f.Now.AddDays(1));
        void Build() => CurrentFirstForegroundStaging.Build(f.SourceDb, f.TargetDb, path, plan, ForegroundOverlapPolicy.SkipOverlaps);
        File.WriteAllText(path, "existing");
        Assert.Throws<IOException>(Build);
        Assert.Equal("existing", File.ReadAllText(path));
        File.Delete(path);
        File.WriteAllText(path + "-wal", "keep me");
        Assert.Throws<InvalidOperationException>(Build);
        Assert.Equal("keep me", File.ReadAllText(path + "-wal"));
        File.Delete(path + "-wal");
        f.Execute(f.TargetDb, "DELETE FROM system_events;");
        var latest = f.Hash(f.TargetDb);
        Assert.Throws<InvalidOperationException>(Build);
        Assert.Equal(latest, f.Hash(f.TargetDb));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void DoesNotInventDurationForClippedEdges()
    {
        using var f = new CategoryImportFixture();
        var source = f.AddApp(f.Source, "editor", @"C:\editor.exe");
        var target = f.AddApp(f.Target, "editor", @"C:\editor.exe");
        SetSession(f, f.SourceDb, source, "10:00", "11:00", 1000);
        SetSession(f, f.TargetDb, target, "10:15", "10:45", 1800000);
        SqliteConnection.ClearAllPools();
        var row = Assert.Single(CurrentFirstForegroundPreview.Read(f.SourceDb, f.TargetDb, f.Now.AddDays(1)).Rows);
        Assert.Equal(ForegroundImportDecision.AmbiguousDuration, row.WithEdges.Decision);
        Assert.Empty(row.WithEdges.Segments);
    }

    private static void SetSession(CategoryImportFixture f, string database, long app, string start, string end, long duration) =>
        f.Execute(database, $"UPDATE foreground_sessions SET started_at='2026-11-22T{start}:00Z', ended_at='2026-11-22T{end}:00Z', last_observed_at='2026-11-22T{end}:00Z', duration_ms={duration} WHERE app_id={app};");

    private static object? Read(string path, string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString());
        c.Open();
        using var command = c.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
