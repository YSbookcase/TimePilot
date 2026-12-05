using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundStagingTests
{
    [Fact]
    public void OnlyNewAppsInheritBackupCategoriesAndSharedCustomCategoriesAreCreatedOnce()
    {
        using var f = new CategoryImportFixture();
        var original = f.AddApp(f.Target, "existing", @"C:\existing.exe");
        var sameApp = f.AddApp(f.Source, "existing", @"C:\existing.exe");
        var first = f.AddApp(f.Source, "first-new", @"C:\first.exe");
        var second = f.AddApp(f.Source, "second-new", @"C:\second.exe");
        var third = f.AddApp(f.Source, "third-new", @"C:\third.exe");
        var currentCategory = f.Target.CreateCustomAppCategory("Shared", "#112233");
        var backupShared = f.Source.CreateCustomAppCategory("Shared", "#FFFFFF");
        var backupNew = f.Source.CreateCustomAppCategory("Backup custom", "#654321");
        f.Target.SetAppPrimaryCategory(original, currentCategory);
        f.Source.SetAppPrimaryCategory(sameApp, backupNew);
        f.Source.SetAppPrimaryCategory(first, backupNew);
        f.Source.SetAppPrimaryCategory(second, backupNew);
        f.Source.SetAppPrimaryCategory(third, backupShared);
        SetSession(f, f.TargetDb, original, "08:00", "08:10", 600000);
        SetSession(f, f.SourceDb, sameApp, "09:00", "09:10", 600000);
        SetSession(f, f.SourceDb, first, "10:00", "10:10", 600000);
        SetSession(f, f.SourceDb, second, "11:00", "11:10", 600000);
        SetSession(f, f.SourceDb, third, "12:00", "12:10", 600000);
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        Assert.Equal(new(false, 4), CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb, approved.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(1L, f.Scalar($"SELECT count(*) FROM apps WHERE id={original} AND primary_category_id={currentCategory} AND primary_category_source='user';"));
        Assert.Equal("#112233", f.Scalar($"SELECT color FROM app_categories WHERE id={currentCategory};"));
        Assert.Equal(1L, f.Scalar($"SELECT count(*) FROM apps WHERE process_name='third-new' AND primary_category_id={currentCategory} AND primary_category_source='import';"));
        Assert.Equal(2L, f.Scalar("""
            SELECT count(*) FROM apps a JOIN app_categories c ON a.primary_category_id=c.id
            WHERE a.process_name IN ('first-new','second-new') AND c.name='Backup custom'
                AND c.color='#654321' AND c.source='import' AND a.primary_category_source='import';
            """));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM app_categories WHERE name='Backup custom';"));
    }

    [Fact]
    public void AChangedCategoryTargetRequiresReviewBeforeAddingTheNewApp()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Source, "new-editor", @"C:\new.exe");
        var category = f.Source.CreateCustomAppCategory("Initially missing", "#112233");
        f.Source.SetAppPrimaryCategory(app, category);
        SetSession(f, f.SourceDb, app, "09:00", "09:10", 600000);
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        f.Target.CreateCustomAppCategory("Initially missing", "#FFFFFF");

        Assert.Equal(new(true, 0), CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb, approved.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(0L, f.Scalar("SELECT count(*) FROM apps WHERE process_name='new-editor';"));
    }

    [Fact]
    public void CombinedImportKeepsCurrentRecordsAndAddsOnlyNonoverlappingForegroundAndIdleRecords()
    {
        using var f = new CategoryImportFixture();
        var incoming = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        var existing = f.AddApp(f.Target, "current-app", @"C:\current.exe");
        SetSession(f, f.SourceDb, incoming, "09:45", "10:00", 900000);
        SetSession(f, f.TargetDb, existing, "11:00", "11:15", 900000);
        AddIdle(f, f.SourceDb, "09:30", "09:45", 900000, 60000, incoming);
        AddIdle(f, f.SourceDb, "11:00", "11:10", 600000, 60000, incoming);
        AddIdle(f, f.SourceDb, "12:30", "12:45", 900000, 120000);
        AddIdle(f, f.TargetDb, "10:15", "10:30", 900000, 120000, existing);
        f.Execute(f.SourceDb, $"""
            INSERT INTO foreground_sessions(app_id,started_at,ended_at,duration_ms,last_observed_at)
            VALUES({incoming},'2026-11-22T10:20:00Z','2026-11-22T10:25:00Z',300000,'2026-11-22T10:25:00Z');
            """);
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeIdle: true);
        var evidence = session.Analyze();
        Assert.Contains(evidence.Preview.Rows, row => row.Default.Decision == ForegroundImportDecision.CurrentIdleOverlap);
        Assert.Contains(evidence.Preview.IdleRows!, row => row.Decision == IdleImportDecision.CurrentActivityOverlap);
        var foregroundBefore = Read(f.TargetDb, "SELECT started_at||'/'||ended_at||'/'||app_id FROM foreground_sessions WHERE id=1;");
        var idleBefore = Read(f.TargetDb, "SELECT started_at||'/'||ended_at||'/'||threshold_ms||'/'||foreground_app_id FROM idle_sessions WHERE id=1;");
        var backupHash = f.Hash(f.Zip);
        var settingsHash = f.Hash(f.Settings);

        Assert.Equal(new(false, 1, 2), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb, evidence.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));

        Assert.Equal(foregroundBefore, Read(f.TargetDb, "SELECT started_at||'/'||ended_at||'/'||app_id FROM foreground_sessions WHERE id=1;"));
        Assert.Equal(idleBefore, Read(f.TargetDb, "SELECT started_at||'/'||ended_at||'/'||threshold_ms||'/'||foreground_app_id FROM idle_sessions WHERE id=1;"));
        Assert.Equal(2L, Read(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(3L, Read(f.TargetDb, "SELECT COUNT(*) FROM idle_sessions;"));
        Assert.Equal(1L, Read(f.TargetDb, """
            SELECT COUNT(*) FROM idle_sessions i JOIN foreground_sessions f ON f.app_id = i.foreground_app_id
            JOIN apps a ON a.id=f.app_id WHERE a.process_name='backup-app' AND i.threshold_ms=60000 AND i.duration_ms=900000;
            """));
        Assert.Equal(1L, Read(f.TargetDb, "SELECT COUNT(*) FROM idle_sessions WHERE foreground_app_id IS NULL AND threshold_ms=120000;"));
        Assert.Equal(backupHash, f.Hash(f.Zip));
        Assert.Equal(settingsHash, f.Hash(f.Settings));
        var after = session.Analyze(refresh: true);
        Assert.Equal(new(false, 0), CurrentFirstForegroundLiveImport.Apply(after.Capture.BackupSnapshot, f.TargetDb, after.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
    }

    [Fact]
    public void CombinedImportRequiresReviewIfOnlyAnIdleCandidateChanges()
    {
        using var f = new CategoryImportFixture();
        var incoming = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        SetSession(f, f.SourceDb, incoming, "09:00", "09:15", 900000);
        AddIdle(f, f.SourceDb, "10:00", "10:30", 1800000, 60000);
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeIdle: true);
        var evidence = session.Analyze();
        AddIdle(f, f.TargetDb, "10:15", "10:20", 300000, 60000);
        Assert.Equal(new(true, 0), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb, evidence.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(0L, Read(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(1L, Read(f.TargetDb, "SELECT COUNT(*) FROM idle_sessions;"));
    }

    [Fact]
    public void AFailedIdleInsertRollsBackForegroundAndNewAppsToo()
    {
        using var f = new CategoryImportFixture();
        var incoming = f.AddApp(f.Source, "backup-app", @"C:\backup.exe");
        SetSession(f, f.SourceDb, incoming, "09:00", "09:15", 900000);
        AddIdle(f, f.SourceDb, "10:00", "10:30", 1800000, 60000, incoming);
        AddIdle(f, f.TargetDb, "12:00", "12:15", 900000, 60000);
        f.Execute(f.TargetDb, "CREATE UNIQUE INDEX test_idle_failure ON idle_sessions(threshold_ms);");
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeIdle: true);
        var evidence = session.Analyze();
        Assert.Throws<SqliteException>(() => CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb, evidence.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(0L, Read(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(0L, Read(f.TargetDb, "SELECT COUNT(*) FROM apps;"));
        Assert.Equal(1L, Read(f.TargetDb, "SELECT COUNT(*) FROM idle_sessions;"));
    }

    private static void AddIdle(CategoryImportFixture f, string path, string start, string end, long duration, long threshold, long? app = null) =>
        f.Execute(path, $"""
            INSERT INTO idle_sessions(started_at,ended_at,duration_ms,threshold_ms,foreground_app_id)
            VALUES('2026-11-22T{start}:00Z','2026-11-22T{end}:00Z',{duration},{threshold},{app?.ToString() ?? "NULL"});
            """);

    [Fact]
    public void LiveImportRetainsNewRecordsAndTheOpenSessionAndIsSafeToRepeat()
    {
        using var f = new CategoryImportFixture();
        var old = f.AddApp(f.Source, "old-editor", @"C:\editor.exe");
        var active = f.AddApp(f.Target, "active-editor", @"C:\active.exe");
        SetSession(f, f.SourceDb, old, "09:00", "09:15", 900000);
        SetSession(f, f.TargetDb, active, "10:00", "10:15", 900000);
        f.BuildZip();
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings);
        var evidence = session.Analyze();
        var preview = evidence.Preview;
        var newer = f.AddApp(f.Target, "opened-after-preview", @"C:\new.exe");
        SetSession(f, f.TargetDb, newer, "11:00", "11:15", 900000);
        f.Execute(f.TargetDb, $"UPDATE foreground_sessions SET ended_at=NULL WHERE app_id={newer};");
        var backupHash = f.Hash(f.SourceDb);
        var settingsHash = f.Hash(f.Settings);
        const string originals = "SELECT group_concat(id||'/'||app_id||'/'||started_at||'/'||coalesce(ended_at,'OPEN')||'/'||last_observed_at) FROM foreground_sessions WHERE id<=2;";
        var before = Read(f.TargetDb, originals);
        var result = CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb, preview, ForegroundOverlapPolicy.SkipOverlaps);
        Assert.Equal(new(false, 1), result);
        Assert.Equal(before, Read(f.TargetDb, originals));
        Assert.Equal(3L, Read(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(backupHash, f.Hash(f.SourceDb));
        Assert.Equal(settingsHash, f.Hash(f.Settings));
        Assert.Equal(new(true, 0), CurrentFirstForegroundLiveImport.Apply(evidence.Capture.BackupSnapshot, f.TargetDb, preview, ForegroundOverlapPolicy.SkipOverlaps));
        var refreshed = session.Analyze(refresh: true);
        Assert.Equal(new(false, 0), CurrentFirstForegroundLiveImport.Apply(refreshed.Capture.BackupSnapshot, f.TargetDb, refreshed.Preview, ForegroundOverlapPolicy.SkipOverlaps));
    }

    [Fact]
    public void LiveImportRequiresReviewIfAnOpenSessionNowCoversTheApprovedInterval()
    {
        using var f = new CategoryImportFixture();
        var old = f.AddApp(f.Source, "editor", @"C:\editor.exe");
        SetSession(f, f.SourceDb, old, "10:00", "10:15", 900000);
        SqliteConnection.ClearAllPools();
        var preview = CurrentFirstForegroundPreview.Read(f.SourceDb, f.TargetDb, DateTimeOffset.UtcNow);
        var active = f.AddApp(f.Target, "active", @"C:\active.exe");
        var second = f.AddApp(f.Target, "closed", @"C:\closed.exe");
        SetSession(f, f.TargetDb, active, "09:00", "09:05", 300000);
        SetSession(f, f.TargetDb, second, "11:00", "11:15", 900000);
        f.Execute(f.TargetDb, $"UPDATE foreground_sessions SET ended_at=NULL WHERE app_id={active};");
        var before = f.Hash(f.TargetDb);
        Assert.Equal(new(true, 0), CurrentFirstForegroundLiveImport.Apply(f.SourceDb, f.TargetDb, preview, ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(before, f.Hash(f.TargetDb));
    }

    [Fact]
    public void LiveImportRollsBackEarlierInsertsAndNewAppsIfAnyInsertFails()
    {
        using var f = new CategoryImportFixture();
        var newApp = f.AddApp(f.Source, "backup-only", @"C:\backup.exe");
        var existing = f.AddApp(f.Source, "editor", @"C:\editor.exe");
        var current = f.AddApp(f.Target, "editor", @"C:\editor.exe");
        SetSession(f, f.SourceDb, newApp, "09:00", "09:15", 900000);
        SetSession(f, f.SourceDb, existing, "10:00", "10:15", 900000);
        SetSession(f, f.TargetDb, current, "12:00", "12:15", 900000);
        f.Execute(f.TargetDb, "CREATE UNIQUE INDEX test_failure ON foreground_sessions(app_id);");
        SqliteConnection.ClearAllPools();
        var preview = CurrentFirstForegroundPreview.Read(f.SourceDb, f.TargetDb, DateTimeOffset.UtcNow);
        Assert.Equal(2, preview.Rows.Count(row => row.Default.Segments.Count == 1));

        Assert.Throws<SqliteException>(() => CurrentFirstForegroundLiveImport.Apply(f.SourceDb, f.TargetDb, preview, ForegroundOverlapPolicy.SkipOverlaps));

        Assert.Equal(1L, Read(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
        Assert.Equal(0L, Read(f.TargetDb, "SELECT COUNT(*) FROM apps WHERE process_name='backup-only';"));
    }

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
        Assert.Equal(1L, Read(result.DatabasePath, """
            SELECT count(*) FROM apps a JOIN app_categories c ON a.primary_category_id=c.id
            WHERE a.process_name='backup-only' AND c.id=(SELECT MIN(id) FROM app_categories)
                AND a.primary_category_source='import' AND a.user_alias IS NULL;
            """));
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
