using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class KeepLaterLiveRestoreTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnalysisReusesWorkspaceAndApplyAlwaysRetainsInternalRollback(bool exportZip)
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        WriteBackup(f);
        var original = KeepLaterLiveRestore.Seal(f.TargetDb);
        var external = Path.Combine(f.Root, "chosen.zip");
        string root;
        using (var capture = KeepLaterPreparationCapture.Capture(f.Zip, f.TargetDb, f.Settings, f.Now.AddDays(1)))
        {
            var first = KeepLaterLivePackage.Create(capture, original, f.Root, analysisOnly: true);
            root = first.DirectoryPath;
            var evidence = capture.NormalizedEvidence;
            var second = KeepLaterLivePackage.Create(capture, original, f.Root, analysisOnly: true);
            Assert.Same(evidence, capture.NormalizedEvidence);
            Assert.Equal(root, second.DirectoryPath);
            Assert.Equal(first.Preparation.PlanSha256, second.Preparation.PlanSha256);
            Assert.False(File.Exists(second.ResultPath));
            Assert.Empty(Directory.GetFiles(root, "*.zip"));
            var ready = second.PrepareForApply(capture, exportZip ? external : null);
            Assert.Equal(exportZip, File.Exists(external));
            if (exportZip) Assert.True(new DataBackupService(f.Root).InspectBackup(external).HasSettings);
            await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyWithOneReopenFailure(ready, f));
            Assert.Equal(original, f.Hash(f.TargetDb));
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(f.TargetDb)!, "*.keep-later-rollback-*.db"));
        }
        Assert.False(Directory.Exists(root));
        Assert.Equal(exportZip, File.Exists(external));
    }

    private static Task ApplyWithOneReopenFailure(KeepLaterLivePackage package, CategoryImportFixture f)
    {
        var calls = 0;
        return KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings, () => ++calls == 1
            ? Task.FromException(new IOException("Synthetic reopen failure")) : Task.CompletedTask, () => { });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitAppChoiceRemapsRetainedRecordsToSelectedBackupApp(bool alternate)
    {
        using var f = new CategoryImportFixture();
        var same = f.AddApp(f.Source, "editor", @"C:\old\editor.exe");
        var other = f.AddApp(f.Source, "backup-only", @"C:\alternate.exe");
        var current = f.AddApp(f.Target, "editor", @"D:\new\editor.exe");
        f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T02:00:00Z', ended_at='2026-11-22T02:10:00Z', last_observed_at='2026-11-22T02:10:00Z', duration_ms=600000;");
        var blocked = Package(f);
        Assert.Contains("app-path-conflict", blocked.Preparation.Blockers);
        var picked = alternate ? other : same;
        var decisions = new Dictionary<long, long> { [current] = picked };
        var resolved = Package(f, decisions);
        decisions.Clear();
        Assert.Empty(resolved.Preparation.Blockers);
        Assert.NotEqual(blocked.Preparation.PlanSha256, resolved.Preparation.PlanSha256);
        Assert.Equal(picked, resolved.Preparation.AppTargets[current]);
        Assert.Equal(picked, Assert.Single(resolved.AppReview).ExplicitTarget!.Id);
        Assert.Equal(picked, Scalar(resolved.ResultPath, "SELECT app_id FROM foreground_sessions WHERE started_at='2026-11-22T02:00:00Z';"));
    }

    [Fact]
    public void AppChoiceCannotClaimAnotherAppsTargetOrOverrideUserCategory()
    {
        using var f = new CategoryImportFixture();
        var same = f.AddApp(f.Source, "editor", @"C:\old\editor.exe");
        var taken = f.AddApp(f.Source, "other", @"C:\other.exe");
        f.AddApp(f.Target, "other", @"C:\other.exe");
        var current = f.AddApp(f.Target, "editor", @"D:\new\editor.exe");
        f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T02:00:00Z', ended_at='2026-11-22T02:10:00Z', last_observed_at='2026-11-22T02:10:00Z', duration_ms=600000;");
        Assert.Throws<InvalidDataException>(() => Package(f, new Dictionary<long, long> { [current] = taken }));
        f.Execute(f.TargetDb, $"UPDATE apps SET primary_category_id=(SELECT MIN(id) FROM app_categories), primary_category_source='user' WHERE id={current};");
        var blocked = Package(f, new Dictionary<long, long> { [current] = same });
        Assert.Contains("user-category-conflict", blocked.Preparation.Blockers);
        Assert.DoesNotContain("app-path-conflict", blocked.Preparation.Blockers);
        Assert.False(File.Exists(blocked.ResultPath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PathDifferenceBlocksOnlyWhenCurrentAppRecordsWillBeRetained(bool later)
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "editor", @"C:\old\editor.exe");
        f.AddApp(f.Target, "editor", @"D:\new\editor.exe");
        if (later)
            f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T02:00:00Z', ended_at='2026-11-22T02:10:00Z', last_observed_at='2026-11-22T02:10:00Z', duration_ms=600000;");
        var package = Package(f);
        Assert.Equal(later, package.Preparation.Blockers.Contains("app-path-conflict"));
        var app = Assert.Single(package.AppReview);
        Assert.Equal(@"C:\old\editor.exe", app.BackupPath);
        Assert.Equal(@"D:\new\editor.exe", app.CurrentPath);
        Assert.Equal(later ? RestoreMappingAction.Conflict : RestoreMappingAction.Match, app.Action);
        Assert.Equal(!later, File.Exists(package.ResultPath));
        if (!later)
            Assert.Equal(@"C:\old\editor.exe", Scalar(package.ResultPath, "SELECT executable_path FROM apps;"));
    }

    [Theory]
    [InlineData("00:30", 0)]
    [InlineData("01:00", 0)]
    [InlineData("02:30", 1)]
    public void CurrentUnclosedRecordUsesOnlyTheConfirmedObservation(string lastObserved, int retained)
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Target, "editor", @"C:\editor.exe");
        f.Execute(f.TargetDb, $"UPDATE foreground_sessions SET ended_at=NULL, last_observed_at='2026-11-22T{lastObserved}:00Z', duration_ms=NULL;");
        var before = f.Hash(f.TargetDb);
        var package = Package(f);
        Assert.Empty(package.Preparation.Blockers);
        Assert.Equal(before, f.Hash(f.TargetDb));
        Assert.Equal((long)retained, Scalar(package.ResultPath, "SELECT COUNT(*) FROM foreground_sessions;"));
        var interval = Assert.Single(package.SessionReview);
        Assert.False(interval.Blocked);
        Assert.Null(interval.End);
        Assert.Equal(retained != 0, interval.RetainedStart.HasValue);
        if (retained != 0)
            Assert.Equal(5400000L, Scalar(package.ResultPath, "SELECT duration_ms FROM foreground_sessions;"));
    }

    [Fact]
    public async Task UpgradedAppsWithoutCategoryConstraintsCanBeRestored()
    {
        using var f = new CategoryImportFixture(legacyApps: true);
        KeepLaterStagingBuilderTests.Populate(f);
        f.Execute(f.TargetDb, "UPDATE apps SET recommended_category_id=primary_category_id;");
        Assert.Equal(0L, Scalar(f.TargetDb, "SELECT count(*) FROM pragma_foreign_key_list('apps');"));
        var package = Package(f);
        await KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings, () => Task.CompletedTask, () => { });
        Assert.Equal("Current custom", Scalar(f.TargetDb, "SELECT c.name FROM apps a JOIN app_categories c ON c.id=a.recommended_category_id WHERE a.process_name='current-app';"));
        Assert.Equal(2L, Scalar(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
    }

    [Theory]
    [InlineData("primary_category_id", "999999")]
    [InlineData("recommended_category_id", "999999")]
    [InlineData("recommended_category_id", "'invalid'")]
    public void LegacyAppsStillRejectInvalidCategoryReferences(string column, string value)
    {
        using var f = new CategoryImportFixture(legacyApps: true);
        KeepLaterStagingBuilderTests.Populate(f);
        f.Execute(f.TargetDb, $"UPDATE apps SET {column}={value};");
        var before = f.Hash(f.TargetDb);
        Assert.Throws<InvalidDataException>(() => Package(f));
        Assert.Equal(before, f.Hash(f.TargetDb));
    }

    internal static KeepLaterLivePackage Package(CategoryImportFixture f, IReadOnlyDictionary<long, long>? appTargets = null,
        IProgress<KeepLaterBuildStage>? progress = null)
    {
        WriteBackup(f);
        var hash = KeepLaterLiveRestore.Seal(f.TargetDb);
        using var capture = KeepLaterPreparationCapture.Capture(f.Zip, f.TargetDb, f.Settings, f.Now.AddDays(1));
        return KeepLaterLivePackage.Create(capture, hash, Path.Combine(f.Root, "safety"), appTargets, progress);
    }

    private static void WriteBackup(CategoryImportFixture f)
    {
        f.BuildZip();
        using (var zip = ZipFile.Open(f.Zip, ZipArchiveMode.Update))
        using (var writer = new StreamWriter(zip.CreateEntry("metadata.json").Open()))
            writer.Write(JsonSerializer.Serialize(new DataBackupMetadata(1, f.Now.AddHours(1), f.Now.AddHours(1), "synthetic")));
    }

    private static object? Scalar(string path, string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        c.Open();
        using var command = c.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    [Fact]
    public async Task AppliesActualTargetAndKeepsSettingsAndVerifiedRollback()
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        var stages = new BuildStages();
        var package = Package(f, progress: stages);
        Assert.Equal(new[] { KeepLaterBuildStage.CheckSnapshots, KeepLaterBuildStage.AnalyzeRecords,
            KeepLaterBuildStage.BuildResult, KeepLaterBuildStage.CreateSafetyBackup }, stages.Values);
        var before = f.Hash(f.TargetDb);
        var settings = f.Hash(f.Settings);
        var reopened = false;
        await KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings, () =>
        {
            Assert.Equal(2L, Scalar(f.TargetDb, "SELECT COUNT(*) FROM foreground_sessions;"));
            reopened = true;
            return Task.CompletedTask;
        }, () => { });
        Assert.True(reopened);
        Assert.Equal(package.ResultHash, f.Hash(f.TargetDb));
        Assert.Equal(settings, f.Hash(f.Settings));
        var receipt = JsonSerializer.Deserialize<KeepLaterSwapReceipt>(File.ReadAllText(f.TargetDb + ".keep-later.json"))!;
        Assert.Equal("Committed", receipt.State);
        Assert.Equal(before, f.Hash(Path.Combine(Path.GetDirectoryName(f.TargetDb)!, receipt.RollbackFile)));
        Assert.False(KeepLaterLiveRestore.RecoverPending(f.TargetDb));
        Assert.True(new DataBackupService(f.Root).InspectBackup(package.SafetyPath).HasSettings);
    }

    [Fact]
    public async Task ReopenFailureRestoresOriginalBytesAndReopensOriginal()
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        var package = Package(f);
        var calls = 0;
        var closeCalls = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings,
            () => ++calls == 1 ? Task.FromException(new IOException("Synthetic reopen failure")) : Task.CompletedTask, () => closeCalls++));
        Assert.Equal(2, calls);
        Assert.Equal(1, closeCalls);
        Assert.Equal(package.SourceHash, f.Hash(f.TargetDb));
        Assert.False(KeepLaterLiveRestore.RecoverPending(f.TargetDb));
    }

    [Fact]
    public async Task RecoveryFailureBlocksFutureStartupAndRetainsEvidence()
    {
        using var f = new CategoryImportFixture();
        var package = Package(f);
        await Assert.ThrowsAsync<KeepLaterRecoveryException>(() => KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings,
            () => Task.FromException(new IOException("Always fails")), () => { }));
        Assert.Throws<InvalidDataException>(() => KeepLaterLiveRestore.RecoverPending(f.TargetDb));
        Assert.True(File.Exists(package.SafetyPath));
    }

    [Theory]
    [InlineData("database")]
    [InlineData("settings")]
    [InlineData("result")]
    [InlineData("safety")]
    public async Task ChangedEvidenceCannotReplaceTarget(string part)
    {
        using var f = new CategoryImportFixture();
        var package = Package(f);
        var path = part switch { "settings" => f.Settings, "result" => package.ResultPath, "safety" => package.SafetyPath, _ => f.TargetDb };
        File.AppendAllText(path, "changed");
        var before = f.Hash(f.TargetDb);
        await Assert.ThrowsAnyAsync<Exception>(() => KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings, () => Task.CompletedTask, () => { }));
        Assert.Equal(before, f.Hash(f.TargetDb));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterruptedSwapRestoresOriginalOnlyWhenEvidenceMatches(bool unexpected)
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        var package = Package(f);
        var name = Path.GetFileName(f.TargetDb) + ".keep-later-rollback-" + Guid.NewGuid().ToString("N") + ".db";
        var incoming = Path.Combine(f.Root, "incoming.db");
        File.Copy(package.ResultPath, incoming);
        File.Replace(incoming, f.TargetDb, Path.Combine(Path.GetDirectoryName(f.TargetDb)!, name));
        File.WriteAllText(f.TargetDb + ".keep-later.json", JsonSerializer.Serialize(new KeepLaterSwapReceipt(1, "Installing", package.SourceHash, package.ResultHash, name)));
        if (unexpected)
        {
            f.Execute(f.TargetDb, "UPDATE apps SET user_alias='unexpected';");
            var before = f.Hash(f.TargetDb);
            Assert.Throws<InvalidDataException>(() => KeepLaterLiveRestore.RecoverPending(f.TargetDb));
            Assert.Equal(before, f.Hash(f.TargetDb));
        }
        else
        {
            Assert.True(KeepLaterLiveRestore.RecoverPending(f.TargetDb));
            Assert.Equal(package.SourceHash, f.Hash(f.TargetDb));
            Assert.False(KeepLaterLiveRestore.RecoverPending(f.TargetDb));
        }
    }

    [Fact]
    public void CrossingAndObservedOpenBackupSessionsAreClippedOnCopiesOnly()
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        f.Execute(f.SourceDb, "UPDATE foreground_sessions SET ended_at=NULL,last_observed_at='2026-11-22T00:30:00Z';");
        f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T00:30:00Z',ended_at='2026-11-22T02:00:00Z',duration_ms=5400000;");
        var backupBefore = f.Hash(f.SourceDb);
        var package = Package(f);
        Assert.Equal(2, package.AdjustedSessions);
        Assert.Empty(package.Preparation.Blockers);
        Assert.Equal(backupBefore, f.Hash(f.SourceDb));
        Assert.Equal("2026-11-22T01:00:00.0000000+00:00", Scalar(package.ResultPath, "SELECT started_at FROM foreground_sessions ORDER BY id DESC LIMIT 1;"));
        Assert.Equal(3600000L, Scalar(package.ResultPath, "SELECT duration_ms FROM foreground_sessions ORDER BY id DESC LIMIT 1;"));
    }

    [Fact]
    public async Task ReopenFailureAfterPartialWritesStillRestoresOriginal()
    {
        using var f = new CategoryImportFixture();
        var package = Package(f);
        var calls = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings,
            () =>
            {
                if (++calls > 1) return Task.CompletedTask;
                f.Execute(f.TargetDb, "INSERT INTO system_events(event_type,occurred_at) VALUES('partial','2026-11-22T05:00:00Z');");
                return Task.FromException(new IOException("Failure after initialization writes"));
            }, () => { }));
        Assert.Equal(package.SourceHash, f.Hash(f.TargetDb));
    }

    [Fact]
    public void RuntimeParentsRemainValidAfterClippingAndAfterCutoffBackupEventsAreReported()
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        f.Execute(f.SourceDb, "UPDATE app_runtime_sessions SET ended_at=NULL; INSERT INTO system_events(event_type,occurred_at) VALUES('after','2026-11-22T02:00:00Z');");
        f.Execute(f.TargetDb, "UPDATE app_runtime_sessions SET started_at='2026-11-22T00:30:00Z',duration_ms=5400000;");
        var package = Package(f);
        Assert.Equal(2, package.AdjustedSessions);
        Assert.Equal(1, package.OmittedBackupRecords);
        Assert.Equal(2L, Scalar(package.ResultPath, "SELECT COUNT(*) FROM app_runtime_sessions WHERE shutdown_reason='restore-boundary';"));
        Assert.Null(Scalar(package.ResultPath, "PRAGMA foreign_key_check;"));
    }

    [Fact]
    public void ReceiptBeforeRenameIsRecoveredWithoutChangingOriginalAndTraversalIsRejected()
    {
        using var f = new CategoryImportFixture();
        var package = Package(f);
        var receipt = new KeepLaterSwapReceipt(1, "Installing", package.SourceHash, package.ResultHash,
            Path.GetFileName(f.TargetDb) + ".keep-later-rollback-" + Guid.NewGuid().ToString("N") + ".db");
        File.WriteAllText(f.TargetDb + ".keep-later.json", JsonSerializer.Serialize(receipt));
        Assert.True(KeepLaterLiveRestore.RecoverPending(f.TargetDb));
        Assert.Equal(package.SourceHash, f.Hash(f.TargetDb));
        File.WriteAllText(f.TargetDb + ".keep-later.json", JsonSerializer.Serialize(receipt with { RollbackFile = "../victim.db" }));
        Assert.Throws<InvalidDataException>(() => KeepLaterLiveRestore.RecoverPending(f.TargetDb));
        Assert.Equal(package.SourceHash, f.Hash(f.TargetDb));
    }

    [Fact]
    public async Task LockedTargetDoesNotReplaceOrLeaveAnInstallingReceipt()
    {
        using var f = new CategoryImportFixture();
        var package = Package(f);
        using (var locked = new FileStream(f.TargetDb, FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAnyAsync<Exception>(() => KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings, () => Task.CompletedTask, () => { }));
        Assert.Equal(package.SourceHash, f.Hash(f.TargetDb));
        Assert.False(KeepLaterLiveRestore.RecoverPending(f.TargetDb));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(f.TargetDb)!, "keep-later-incoming-*"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnresolvedOpenSessionsAreReportedWithoutCreatingSafetyBackupOrResult(bool inBackup)
    {
        using var f = new CategoryImportFixture();
        f.Execute(inBackup ? f.SourceDb : f.TargetDb,
            "INSERT INTO idle_sessions(started_at,threshold_ms) VALUES('2026-11-22T00:00:00Z',60000);");
        var original = f.Hash(f.TargetDb);
        var stages = new BuildStages();
        var package = Package(f, progress: stages);
        Assert.Equal(new[] { KeepLaterBuildStage.CheckSnapshots, KeepLaterBuildStage.AnalyzeRecords }, stages.Values);
        Assert.Contains("open-sessions", package.Preparation.Blockers);
        Assert.Equal(inBackup ? 1 : 0, package.Preparation.BackupOpenSessions);
        Assert.Equal(inBackup ? 0 : 1, package.Preparation.CurrentOpenSessions);
        var unresolved = Assert.Single(package.SessionReview);
        Assert.True(unresolved.Blocked);
        Assert.Equal(inBackup, unresolved.FromBackup);
        Assert.False(File.Exists(package.SafetyPath));
        Assert.False(File.Exists(package.ResultPath));
        await Assert.ThrowsAsync<InvalidOperationException>(() => KeepLaterLiveRestore.ApplyAsync(package, f.TargetDb, f.Settings,
            () => throw new Xunit.Sdk.XunitException("Blocked restore must not reopen storage."), () => { }));
        Assert.Equal(original, f.Hash(f.TargetDb));
    }

    private sealed class BuildStages : IProgress<KeepLaterBuildStage>
    {
        public List<KeepLaterBuildStage> Values { get; } = [];
        public void Report(KeepLaterBuildStage value) => Values.Add(value);
    }
}
