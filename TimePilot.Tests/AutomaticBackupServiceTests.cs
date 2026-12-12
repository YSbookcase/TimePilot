using Microsoft.Data.Sqlite;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests
{
    public sealed class AutomaticBackupServiceTests
    {
        [Fact]
        public void ScheduledCatchUpCreatesOneBackupAndReopenDoesNotDuplicateIt()
        {
            var paths = CreateTestPaths();
            try
            {
                CreateValidDatabase(paths.DatabasePath);
                var sourceBefore = File.ReadAllBytes(paths.DatabasePath);
                var settingsPath = Path.Combine(paths.DataDirectory, "settings.json");
                var settings = AppSettings.Load(settingsPath);
                settings.SetAutomaticBackup(true, paths.BackupDirectory, 14, localMinute: 9 * 60);
                var now = new DateTimeOffset(2026, 12, 13, 11, 0, 0, TimeZoneInfo.Local.GetUtcOffset(
                    new DateTime(2026, 12, 13, 11, 0, 0)));
                File.SetLastWriteTimeUtc(paths.DatabasePath, now.AddHours(-2).UtcDateTime);
                var service = new AutomaticBackupService(paths.DataDirectory);

                var early = now.AddHours(-3);
                Assert.False(AutomaticBackupSchedule.Plan(early, settings.AutomaticBackupLocalMinute,
                    TimeZoneInfo.Local, TimeSpan.FromHours(1), settings.AutomaticBackupLastFailureAt).ShouldCheck);
                Assert.False(Directory.Exists(paths.BackupDirectory));

                Assert.True(AutomaticBackupSchedule.Plan(now, settings.AutomaticBackupLocalMinute,
                    TimeZoneInfo.Local, TimeSpan.FromHours(1), settings.AutomaticBackupLastFailureAt).ShouldCheck);
                var result = service.CreateIfDue(paths.BackupDirectory, 14, now, null);
                Assert.Equal(AutomaticBackupResultKind.Created, result.Kind);
                Assert.True(new DataBackupService(paths.DataDirectory).InspectBackup(result.BackupPath!).HasDatabase);
                settings.RecordAutomaticBackupSuccess(now, result.BackupPath!);

                settings = AppSettings.Load(settingsPath);
                File.SetLastWriteTimeUtc(paths.DatabasePath, now.AddMinutes(1).UtcDateTime);
                var reopened = service.CreateIfDue(paths.BackupDirectory, 14, now.AddMinutes(5),
                    settings.AutomaticBackupLastSuccessAt);
                Assert.Equal(AutomaticBackupResultKind.SkippedAlreadyCreatedToday, reopened.Kind);
                Assert.Single(Directory.GetFiles(paths.BackupDirectory, "*.zip"));
                Assert.Equal(sourceBefore, File.ReadAllBytes(paths.DatabasePath));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_CreatesValidatedBackupAndAppliesRetentionPolicy()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                File.WriteAllText(Path.Combine(paths.DataDirectory, "settings.json"), "{}");
                Directory.CreateDirectory(paths.BackupDirectory);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-19-010000", 3);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-20-010000", 2);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-21-010000", 1);
                var manualBackup = Path.Combine(paths.BackupDirectory, "manual-backup.zip");
                File.WriteAllText(manualBackup, "keep");

                var service = new AutomaticBackupService(paths.DataDirectory);
                var result = service.CreateIfDue(
                    paths.BackupDirectory,
                    retentionCount: 2,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero),
                    lastSuccessAt: null);

                Assert.Equal(AutomaticBackupResultKind.Created, result.Kind);
                Assert.NotNull(result.BackupPath);
                Assert.True(File.Exists(result.BackupPath));
                Assert.Equal(2, result.DeletedBackupCount);
                Assert.Equal(
                    2,
                    Directory.EnumerateFiles(
                        paths.BackupDirectory,
                        $"{AutomaticBackupService.FileNamePrefix}*.zip").Count());
                Assert.True(File.Exists(manualBackup));
                Assert.True(new DataBackupService(paths.DataDirectory)
                    .InspectBackup(result.BackupPath!).HasDatabase);
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_SkipsWhenBackupWasAlreadyCreatedToday()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                File.SetLastWriteTimeUtc(paths.DatabasePath, new DateTime(2026, 9, 22, 11, 0, 0, DateTimeKind.Utc));
                var service = new AutomaticBackupService(paths.DataDirectory);

                var result = service.CreateIfDue(
                    paths.BackupDirectory,
                    retentionCount: 14,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 9, 22, 10, 0, 0, TimeSpan.Zero));

                Assert.Equal(AutomaticBackupResultKind.SkippedAlreadyCreatedToday, result.Kind);
                Assert.False(Directory.Exists(paths.BackupDirectory));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_TrimsExtraAutomaticBackupsWhenTodaysBackupAlreadyExists()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                File.SetLastWriteTimeUtc(paths.DatabasePath, new DateTime(2026, 9, 22, 11, 0, 0, DateTimeKind.Utc));
                Directory.CreateDirectory(paths.BackupDirectory);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-18-010000", 4);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-19-010000", 3);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-20-010000", 2);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-21-010000", 1);
                var manualBackup = Path.Combine(paths.BackupDirectory, "ActiveLogbook-backup-2026-09-21-0900.zip");
                File.WriteAllText(manualBackup, "keep");

                var service = new AutomaticBackupService(paths.DataDirectory);
                var result = service.CreateIfDue(
                    paths.BackupDirectory,
                    retentionCount: 2,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 9, 22, 10, 0, 0, TimeSpan.Zero));

                Assert.Equal(AutomaticBackupResultKind.SkippedAlreadyCreatedToday, result.Kind);
                Assert.Equal(2, result.DeletedBackupCount);
                var remaining = Directory.EnumerateFiles(
                    paths.BackupDirectory,
                    $"{AutomaticBackupService.FileNamePrefix}*.zip").ToList();
                Assert.Equal(2, remaining.Count);
                Assert.Contains(remaining, path => path.Contains("2026-09-21-010000", StringComparison.Ordinal));
                Assert.Contains(remaining, path => path.Contains("2026-09-20-010000", StringComparison.Ordinal));
                Assert.True(File.Exists(manualBackup));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_KeepsNewestFileNameWhenOlderBackupWasTouchedLater()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                File.SetLastWriteTimeUtc(paths.DatabasePath, new DateTime(2026, 9, 22, 11, 0, 0, DateTimeKind.Utc));
                Directory.CreateDirectory(paths.BackupDirectory);
                var oldestBackup = CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-01-010000", 10);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-20-010000", 2);
                File.SetLastWriteTimeUtc(oldestBackup, DateTime.UtcNow);

                var service = new AutomaticBackupService(paths.DataDirectory);
                var result = service.CreateIfDue(
                    paths.BackupDirectory,
                    retentionCount: 1,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 9, 22, 10, 0, 0, TimeSpan.Zero));

                Assert.Equal(1, result.DeletedBackupCount);
                var remaining = Directory.EnumerateFiles(
                    paths.BackupDirectory,
                    $"{AutomaticBackupService.FileNamePrefix}*.zip").Single();
                Assert.Contains("2026-09-20-010000", remaining, StringComparison.Ordinal);
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_SkipsWhenDatabaseHasNotChangedSinceLastBackup()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                File.SetLastWriteTimeUtc(paths.DatabasePath, new DateTime(2026, 9, 21, 9, 0, 0, DateTimeKind.Utc));
                var service = new AutomaticBackupService(paths.DataDirectory);

                var result = service.CreateIfDue(
                    paths.BackupDirectory,
                    retentionCount: 14,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 9, 21, 10, 0, 0, TimeSpan.Zero));

                Assert.Equal(AutomaticBackupResultKind.SkippedUnchanged, result.Kind);
                Assert.False(Directory.Exists(paths.BackupDirectory));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_RejectsBackupFolderInsideApplicationData()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                var service = new AutomaticBackupService(paths.DataDirectory);

                Assert.Throws<InvalidOperationException>(() => service.CreateIfDue(
                    Path.Combine(paths.DataDirectory, "backups"),
                    retentionCount: 14,
                    DateTimeOffset.UtcNow,
                    lastSuccessAt: null));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_ReportsFailureWhenBackupLocationCannotBeCreated()
        {
            var paths = CreateTestPaths();

            try
            {
                CreateValidDatabase(paths.DatabasePath);
                var filePath = Path.Combine(paths.Root, "not-a-directory");
                File.WriteAllText(filePath, "occupied");
                var service = new AutomaticBackupService(paths.DataDirectory);

                Assert.ThrowsAny<IOException>(() => service.CreateIfDue(
                    filePath,
                    retentionCount: 14,
                    DateTimeOffset.UtcNow,
                    lastSuccessAt: null));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_LeavesExistingBackupsAloneWhenTheNewFileNameCollides()
        {
            var paths = CreateTestPaths();
            try
            {
                CreateValidDatabase(paths.DatabasePath);
                var now = new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero);
                var service = new AutomaticBackupService(paths.DataDirectory);
                var first = service.CreateIfDue(paths.BackupDirectory, 2, now, lastSuccessAt: null);
                var existingPath = Assert.IsType<string>(first.BackupPath);
                var original = File.ReadAllBytes(existingPath);
                var older = CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-19-010000", 5);

                Assert.ThrowsAny<IOException>(() =>
                    service.CreateIfDue(paths.BackupDirectory, 1, now, lastSuccessAt: null));

                Assert.Equal(original, File.ReadAllBytes(existingPath));
                Assert.True(new DataBackupService(paths.DataDirectory).InspectBackup(existingPath).HasDatabase);
                Assert.True(File.Exists(older));
                Assert.Equal(2, Directory.EnumerateFiles(paths.BackupDirectory).Count());
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_ProtectsCreatedBackupAfterClockMovesBackwards()
        {
            var paths = CreateTestPaths();
            try
            {
                CreateValidDatabase(paths.DatabasePath);
                Directory.CreateDirectory(paths.BackupDirectory);
                var futureBackup = CreateOldAutomaticBackup(paths.BackupDirectory, "2030-09-22-010000", 1);

                var result = new AutomaticBackupService(paths.DataDirectory).CreateIfDue(
                    paths.BackupDirectory, 1,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero), null);

                Assert.Equal(AutomaticBackupResultKind.Created, result.Kind);
                Assert.True(File.Exists(result.BackupPath));
                Assert.False(File.Exists(futureBackup));
                Assert.Equal(1, result.DeletedBackupCount);
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_ContinuesRetentionWhenAnOldBackupIsLocked()
        {
            var paths = CreateTestPaths();
            try
            {
                CreateValidDatabase(paths.DatabasePath);
                Directory.CreateDirectory(paths.BackupDirectory);
                var lockedBackup = CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-20-010000", 2);
                var olderBackup = CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-19-010000", 3);
                using var locked = new FileStream(lockedBackup, FileMode.Open, FileAccess.Read, FileShare.None);

                var result = new AutomaticBackupService(paths.DataDirectory).CreateIfDue(
                    paths.BackupDirectory, 1,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero), null);

                Assert.Equal(AutomaticBackupResultKind.Created, result.Kind);
                Assert.True(File.Exists(result.BackupPath));
                Assert.True(File.Exists(lockedBackup));
                Assert.False(File.Exists(olderBackup));
                Assert.Equal(1, result.DeletedBackupCount);
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        [Fact]
        public void CreateIfDue_TrimsUnchangedDatabaseBackupsWithoutTouchingOtherFiles()
        {
            var paths = CreateTestPaths();
            try
            {
                CreateValidDatabase(paths.DatabasePath);
                File.SetLastWriteTimeUtc(paths.DatabasePath, new DateTime(2026, 9, 20, 9, 0, 0, DateTimeKind.Utc));
                Directory.CreateDirectory(paths.BackupDirectory);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-19-010000", 3);
                CreateOldAutomaticBackup(paths.BackupDirectory, "2026-09-20-010000", 2);
                var preserved = new[]
                {
                    "manual.zip", "ActiveLogbook-before-development-test.zip", "safety.zip", "timepilot.db",
                    "ActiveLogbook-auto-backup-manual-copy.zip",
                    "ActiveLogbook-auto-backup-2026-09-20-010000-copy.zip",
                    "ActiveLogbook-auto-backup-2026-02-30-010000.zip"
                };
                foreach (var name in preserved)
                    File.WriteAllText(Path.Combine(paths.BackupDirectory, name), "keep");

                var result = new AutomaticBackupService(paths.DataDirectory).CreateIfDue(
                    paths.BackupDirectory, 1,
                    new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 9, 21, 10, 0, 0, TimeSpan.Zero));

                Assert.Equal(AutomaticBackupResultKind.SkippedUnchanged, result.Kind);
                Assert.Equal(1, result.DeletedBackupCount);
                foreach (var name in preserved)
                    Assert.Equal("keep", File.ReadAllText(Path.Combine(paths.BackupDirectory, name)));
            }
            finally
            {
                DeleteTestRoot(paths.Root);
            }
        }

        private static BackupTestPaths CreateTestPaths()
        {
            var root = Path.Combine(Path.GetTempPath(), $"TimePilotAutomaticBackup-{Guid.NewGuid():N}");
            var dataDirectory = Path.Combine(root, "data");
            Directory.CreateDirectory(dataDirectory);
            return new BackupTestPaths(
                root,
                dataDirectory,
                Path.Combine(dataDirectory, "timepilot.db"),
                Path.Combine(root, "external-backups"));
        }

        private static void CreateValidDatabase(string path)
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false
            }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE apps (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
                CREATE TABLE foreground_sessions (id INTEGER PRIMARY KEY);
                CREATE TABLE idle_sessions (id INTEGER PRIMARY KEY);
                CREATE TABLE app_runtime_sessions (id INTEGER PRIMARY KEY);
                CREATE TABLE process_runtime_sessions (id INTEGER PRIMARY KEY);
                INSERT INTO apps (name) VALUES ('ActiveLogbook');
                """;
            command.ExecuteNonQuery();
        }

        private static string CreateOldAutomaticBackup(string directory, string timestamp, int ageDays)
        {
            var path = Path.Combine(directory, $"{AutomaticBackupService.FileNamePrefix}{timestamp}.zip");
            File.WriteAllText(path, "old");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-ageDays));
            return path;
        }

        private static void DeleteTestRoot(string root)
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }

        private sealed record BackupTestPaths(
            string Root,
            string DataDirectory,
            string DatabasePath,
            string BackupDirectory);
    }
}
