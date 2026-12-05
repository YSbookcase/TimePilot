using System.IO.Compression;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24
{
    internal sealed class DataBackupService
    {
        private const string ReadmeEntryName = "README.txt";
        private const string MetadataEntryName = "metadata.json";
        private const string DatabaseEntryName = "timepilot.db";
        private const string SettingsEntryName = "settings.json";
        private const string LogsDirectoryName = "logs";

        private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);
        private static readonly string[] RequiredDatabaseTables =
        [
            "apps",
            "foreground_sessions",
            "idle_sessions",
            "app_runtime_sessions",
            "process_runtime_sessions"
        ];

        private readonly string _dataDirectory;
        private readonly string _databasePath;
        private readonly string _settingsPath;

        public DataBackupService()
            : this(AppDataPaths.DataDirectory)
        {
        }

        internal DataBackupService(string dataDirectory)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
                throw new ArgumentException("The data directory is required.", nameof(dataDirectory));

            _dataDirectory = Path.GetFullPath(dataDirectory);
            _databasePath = Path.Combine(_dataDirectory, DatabaseEntryName);
            _settingsPath = Path.Combine(_dataDirectory, SettingsEntryName);
        }

        public IReadOnlyList<string> CreateBackup(
            string zipFilePath,
            DateTimeOffset createdAt,
            IProgress<DataBackupProgressStage>? progress = null,
            bool overwrite = true,
            bool includeLogs = true,
            bool requireDatabase = false)
        {
            progress?.Report(DataBackupProgressStage.Preparing);
            var directory = Path.GetDirectoryName(zipFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var tempFilePath = Path.Combine(
                string.IsNullOrWhiteSpace(directory) ? Path.GetTempPath() : directory,
                $"TimePilot-backup-{Guid.NewGuid():N}.tmp");

            var entries = new List<string>();
            try
            {
                using (var archive = ZipFile.Open(tempFilePath, ZipArchiveMode.Create))
                {
                    WriteTextEntry(archive, MetadataEntryName, BuildMetadata(createdAt));
                    entries.Add(MetadataEntryName);

                    WriteTextEntry(archive, ReadmeEntryName, BuildReadme(createdAt));
                    entries.Add(ReadmeEntryName);

                    AddDatabaseIfExists(archive, entries, progress);
                    if (requireDatabase && !entries.Contains(DatabaseEntryName))
                        throw new IOException("The database could not be included in the backup.");
                    progress?.Report(DataBackupProgressStage.CompressingFiles);
                    AddFileIfExists(archive, _settingsPath, SettingsEntryName, entries);

                    var logsDirectory = Path.Combine(_dataDirectory, LogsDirectoryName);
                    if (includeLogs && Directory.Exists(logsDirectory))
                    {
                        foreach (var logFile in Directory.EnumerateFiles(logsDirectory))
                        {
                            var entryName = $"{LogsDirectoryName}/{Path.GetFileName(logFile)}";
                            AddFileIfExists(archive, logFile, entryName, entries);
                        }
                    }
                }

                progress?.Report(DataBackupProgressStage.VerifyingBackup);
                _ = InspectBackup(tempFilePath);
                progress?.Report(DataBackupProgressStage.Finalizing);
                File.Move(tempFilePath, zipFilePath, overwrite);
            }
            finally
            {
                TryDeleteFile(tempFilePath);
            }

            return entries;
        }

        public DataBackupRestorePlan InspectBackup(string zipFilePath)
        {
            using var archive = OpenBackupArchive(zipFilePath);
            var hasDatabase = archive.GetEntry(DatabaseEntryName) is not null;
            var hasSettings = archive.GetEntry(SettingsEntryName) is not null;
            var logCount = archive.Entries.Count(entry =>
                entry.FullName.StartsWith($"{LogsDirectoryName}/", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(entry.Name));
            var createdAt = ReadMetadataCreatedAt(archive);

            if (!hasDatabase)
                throw new InvalidDataException(UiText.Main.DataRestoreMissingDatabase);

            var backupCounts = InspectDatabaseEntry(archive);
            return new DataBackupRestorePlan(
                hasDatabase,
                hasSettings,
                logCount,
                createdAt,
                backupCounts,
                DetailedComparison: null);
        }

        public DataBackupDetailedComparison? InspectBackupDetailedComparison(string zipFilePath, DateTimeOffset? observedAt = null,
            IProgress<RestoreAnalysisProgress>? progress = null)
        {
            using var archive = OpenBackupArchive(zipFilePath);
            if (archive.GetEntry(DatabaseEntryName) is null)
                throw new InvalidDataException(UiText.Main.DataRestoreMissingDatabase);

            return InspectDetailedComparisonIfAvailable(archive, observedAt, progress);
        }

        public DataBackupRestoreResult RestoreBackup(string zipFilePath)
        {
            var plan = InspectBackup(zipFilePath);
            Directory.CreateDirectory(_dataDirectory);

            SqliteConnection.ClearAllPools();
            using var archive = ZipFile.OpenRead(zipFilePath);
            var restoredFiles = new List<string>();
            RestoreEntry(archive, DatabaseEntryName, _databasePath, restoredFiles);

            if (plan.HasSettings)
                RestoreEntry(archive, SettingsEntryName, _settingsPath, restoredFiles);

            var logEntries = archive.Entries
                .Where(entry =>
                    entry.FullName.StartsWith($"{LogsDirectoryName}/", StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(entry.Name))
                .ToList();
            if (logEntries.Count > 0)
            {
                var logsDirectory = Path.Combine(_dataDirectory, LogsDirectoryName);
                Directory.CreateDirectory(logsDirectory);
                foreach (var entry in logEntries)
                {
                    var destinationPath = Path.Combine(logsDirectory, Path.GetFileName(entry.FullName));
                    entry.ExtractToFile(destinationPath, overwrite: true);
                    restoredFiles.Add(entry.FullName);
                }
            }

            return new DataBackupRestoreResult(restoredFiles);
        }

        private static ZipArchive OpenBackupArchive(string zipFilePath)
        {
            try
            {
                return ZipFile.OpenRead(zipFilePath);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                throw new InvalidDataException(UiText.Main.DataRestoreInvalidBackup(ex.Message), ex);
            }
        }

        private static void AddFileIfExists(
            ZipArchive archive,
            string sourcePath,
            string entryName,
            List<string> entries)
        {
            if (!File.Exists(sourcePath))
                return;

            archive.CreateEntryFromFile(sourcePath, entryName, CompressionLevel.Optimal);
            entries.Add(entryName);
        }

        private void AddDatabaseIfExists(
            ZipArchive archive,
            List<string> entries,
            IProgress<DataBackupProgressStage>? progress)
        {
            if (!File.Exists(_databasePath))
                return;

            var tempPath = Path.Combine(
                Path.GetTempPath(),
                $"TimePilot-backup-{Guid.NewGuid():N}.db");

            try
            {
                progress?.Report(DataBackupProgressStage.CopyingDatabase);
                using (var source = new SqliteConnection(new SqliteConnectionStringBuilder
                       {
                           DataSource = _databasePath,
                           Mode = SqliteOpenMode.ReadOnly,
                           Pooling = false
                       }.ToString()))
                using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
                       {
                           DataSource = tempPath,
                           Pooling = false
                       }.ToString()))
                {
                    source.Open();
                    destination.Open();
                    BackupDatabaseWithRetry(source, destination);
                }

                SqliteConnection.ClearAllPools();
                archive.CreateEntryFromFile(tempPath, DatabaseEntryName, CompressionLevel.Optimal);
                entries.Add(DatabaseEntryName);
            }
            finally
            {
                TryDeleteFile(tempPath);
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        internal static void BackupDatabaseWithRetry(
            SqliteConnection source,
            SqliteConnection destination,
            TimeSpan? retryTimeout = null,
            Action? beforeRetry = null)
        {
            var timeout = retryTimeout ?? TimeSpan.FromSeconds(5);
            if (timeout < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(retryTimeout));
            var watch = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    // BackupDatabase bypasses command busy-timeout retries in Microsoft.Data.Sqlite.
                    source.BackupDatabase(destination);
                    return;
                }
                catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
                {
                    var remaining = timeout - watch.Elapsed;
                    if (remaining <= TimeSpan.Zero)
                        throw new TimeoutException(UiText.CurrentLanguage == UiLanguage.English
                            ? "The database is busy. The backup was stopped without applying changes. Wait for other data operations to finish and try again."
                            : "데이터베이스 잠금이 해제되지 않아 백업을 중단했습니다. 다른 데이터 작업이 끝난 뒤 다시 시도하세요. 백업을 이용한 후속 변경은 진행하지 않습니다.", ex);
                    beforeRetry?.Invoke();
                    Thread.Sleep(remaining < TimeSpan.FromMilliseconds(50) ? remaining : TimeSpan.FromMilliseconds(50));
                }
            }
        }

        private static void RestoreEntry(
            ZipArchive archive,
            string entryName,
            string destinationPath,
            List<string> restoredFiles)
        {
            var entry = archive.GetEntry(entryName);
            if (entry is null)
                return;

            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            entry.ExtractToFile(destinationPath, overwrite: true);
            restoredFiles.Add(entryName);
        }

        private static DataBackupRecordCounts InspectDatabaseEntry(ZipArchive archive)
        {
            var entry = archive.GetEntry(DatabaseEntryName);
            if (entry is null)
                throw new InvalidDataException(UiText.Main.DataRestoreMissingDatabase);

            var tempPath = Path.Combine(
                Path.GetTempPath(),
                $"TimePilot-restore-validate-{Guid.NewGuid():N}.db");

            try
            {
                entry.ExtractToFile(tempPath, overwrite: true);
                using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
                {
                    DataSource = tempPath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString());
                connection.Open();

                ValidateIntegrity(connection);
                ValidateRequiredTables(connection);
                return CountDatabaseRecords(connection);
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new InvalidDataException(UiText.Main.DataRestoreInvalidBackup(ex.Message), ex);
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                TryDeleteFile(tempPath);
            }
        }

        private DataBackupDetailedComparison? InspectDetailedComparisonIfAvailable(ZipArchive archive, DateTimeOffset? observedAt,
            IProgress<RestoreAnalysisProgress>? progress)
        {
            if (!File.Exists(_databasePath))
                return null;

            var backupTempPath = Path.Combine(
                Path.GetTempPath(),
                $"TimePilot-restore-backup-analysis-{Guid.NewGuid():N}.db");
            var currentTempPath = Path.Combine(
                Path.GetTempPath(),
                $"TimePilot-restore-current-analysis-{Guid.NewGuid():N}.db");

            try
            {
                var entry = archive.GetEntry(DatabaseEntryName);
                if (entry is null)
                    return null;

                progress?.Report(new(RestoreAnalysisStage.ExtractBackup));
                entry.ExtractToFile(backupTempPath, overwrite: true);
                progress?.Report(new(RestoreAnalysisStage.SnapshotCurrent));
                CreateDatabaseSnapshot(_databasePath, currentTempPath);

                using var backupConnection = OpenReadOnlyConnection(backupTempPath);
                using var currentConnection = OpenReadOnlyConnection(currentTempPath);
                var backupIntervals = ReadComparisonIntervals(backupConnection, progress, RestoreAnalysisStage.ReadBackup);
                var currentIntervals = ReadComparisonIntervals(currentConnection, progress, RestoreAnalysisStage.ReadCurrent);

                progress?.Report(new(RestoreAnalysisStage.Compare, 0, 4));
                var foreground = CompareTable("foreground_sessions", backupIntervals.ForegroundSessions, currentIntervals.ForegroundSessions);
                progress?.Report(new(RestoreAnalysisStage.Compare, 1, 4));
                var idle = CompareTable("idle_sessions", backupIntervals.IdleSessions, currentIntervals.IdleSessions);
                progress?.Report(new(RestoreAnalysisStage.Compare, 2, 4));
                var runtime = CompareTable("app_runtime_sessions", backupIntervals.AppRuntimeSessions, currentIntervals.AppRuntimeSessions);
                progress?.Report(new(RestoreAnalysisStage.Compare, 3, 4));
                var process = CompareTable("process_runtime_sessions", backupIntervals.ProcessRuntimeSessions, currentIntervals.ProcessRuntimeSessions);
                progress?.Report(new(RestoreAnalysisStage.Compare, 4, 4));
                var preview = KeepLaterRestorePreviewReader.Read(backupConnection, currentConnection,
                    ReadMetadataCreatedAt(archive), observedAt ?? DateTimeOffset.UtcNow, progress);
                progress?.Report(new(RestoreAnalysisStage.PrepareMapping));
                CategoryImportState? backupIdentity = null, currentIdentity = null;
                try
                {
                    backupIdentity = CategoryImportService.ReadState(backupConnection);
                    currentIdentity = CategoryImportService.ReadState(currentConnection);
                }
                catch (Exception ex) when (ex is SqliteException or InvalidDataException)
                {
                    // Keep record diagnostics available, but block preparation for unsupported identity schemas.
                    backupIdentity = null;
                    currentIdentity = null;
                }
                static string HashSnapshot(string path)
                {
                    using var file = File.OpenRead(path);
                    return Convert.ToHexString(SHA256.HashData(file));
                }
                var preparation = KeepLaterRestorePreparation.Build(preview, backupIdentity, currentIdentity,
                    HashSnapshot(backupTempPath), HashSnapshot(currentTempPath), backupHasSettings: archive.GetEntry(SettingsEntryName) is not null);
                return new DataBackupDetailedComparison(foreground, idle, runtime, process, preview, preparation);
            }
            catch
            {
                return null;
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                TryDeleteFile(backupTempPath);
                TryDeleteFile(currentTempPath);
            }
        }

        internal static void CreateDatabaseSnapshot(string sourcePath, string destinationPath)
        {
            using var source = OpenReadOnlyConnection(sourcePath);
            using var destination = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = destinationPath,
                Pooling = false
            }.ToString());

            destination.Open();
            BackupDatabaseWithRetry(source, destination);
        }

        private static DataBackupTableComparison CompareTable(
            string tableName,
            IReadOnlyList<RestoreAnalysisInterval> backupIntervals,
            IReadOnlyList<RestoreAnalysisInterval> currentIntervals)
        {
            return new DataBackupTableComparison(
                tableName,
                RestoreIntervalComparisonService.Compare(backupIntervals, currentIntervals),
                RestoreIntervalComparisonService.Compare(currentIntervals, backupIntervals));
        }

        private static DataBackupComparisonIntervals ReadComparisonIntervals(SqliteConnection connection,
            IProgress<RestoreAnalysisProgress>? progress, RestoreAnalysisStage stage)
        {
            var completed = 0;
            progress?.Report(new(stage, 0, 4));
            IReadOnlyList<RestoreAnalysisInterval> Read(string table, string start, string end, string? appId)
            {
                var rows = ReadSessionIntervals(connection, table, start, end, appId);
                progress?.Report(new(stage, ++completed, 4));
                return rows;
            }
            return new DataBackupComparisonIntervals(
                ForegroundSessions: Read(
                    "foreground_sessions",
                    "started_at",
                    GetBestEndColumn(connection, "foreground_sessions", "ended_at", "last_observed_at"),
                    "app_id"),
                IdleSessions: Read(
                    "idle_sessions",
                    "started_at",
                    "ended_at",
                    "foreground_app_id"),
                AppRuntimeSessions: Read(
                    "app_runtime_sessions",
                    "started_at",
                    GetBestEndColumn(connection, "app_runtime_sessions", "ended_at", "last_heartbeat_at"),
                    appId: null),
                ProcessRuntimeSessions: Read(
                    "process_runtime_sessions",
                    "started_at",
                    GetBestEndColumn(connection, "process_runtime_sessions", "ended_at", "last_observed_at"),
                    "app_id"));
        }

        private static string GetBestEndColumn(SqliteConnection connection, string tableName, string primaryColumn, string fallbackColumn)
        {
            if (ColumnExists(connection, tableName, fallbackColumn))
                return $"COALESCE({primaryColumn}, {fallbackColumn})";

            return primaryColumn;
        }

        private static IReadOnlyList<RestoreAnalysisInterval> ReadSessionIntervals(
            SqliteConnection connection,
            string tableName,
            string startColumn,
            string endExpression,
            string? appIdColumn)
        {
            if (!TableExists(connection, tableName))
                return [];

            var intervals = new List<RestoreAnalysisInterval>();
            using var command = connection.CreateCommand();
            var matchKeyExpression = appIdColumn is null
                ? "NULL"
                : "a.process_name";
            var joinClause = appIdColumn is null
                ? ""
                : $"LEFT JOIN apps a ON a.id = s.{appIdColumn}";
            command.CommandText = $"""
                SELECT s.{startColumn},
                       {endExpression},
                       {matchKeyExpression}
                FROM {tableName} s
                {joinClause}
                WHERE {endExpression} IS NOT NULL;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.GetValue(0) is not string startText || reader.GetValue(1) is not string endText
                    || !DateTimeOffset.TryParse(startText, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var startedAt)
                    || !DateTimeOffset.TryParse(endText, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var endedAt))
                    continue;
                var matchKey = reader.IsDBNull(2) ? null : reader.GetString(2);
                if (string.IsNullOrWhiteSpace(matchKey))
                    matchKey = null;

                intervals.Add(new RestoreAnalysisInterval(startedAt, endedAt, matchKey));
            }

            return intervals;
        }

        private static bool ColumnExists(SqliteConnection connection, string tableName, string columnName)
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info({tableName});";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static SqliteConnection OpenReadOnlyConnection(string databasePath)
        {
            var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            connection.Open();
            return connection;
        }

        private static DataBackupRecordCounts CountDatabaseRecords(SqliteConnection connection)
        {
            return new DataBackupRecordCounts(
                Apps: CountRows(connection, "apps"),
                ForegroundSessions: CountRows(connection, "foreground_sessions"),
                IdleSessions: CountRows(connection, "idle_sessions"),
                AppRuntimeSessions: CountRows(connection, "app_runtime_sessions"),
                ProcessRuntimeSessions: CountRows(connection, "process_runtime_sessions"),
                SystemEvents: TableExists(connection, "system_events") ? CountRows(connection, "system_events") : 0);
        }

        private static int CountRows(SqliteConnection connection, string tableName)
        {
            if (!TableExists(connection, tableName))
                return 0;

            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
            return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }


        private static void ValidateIntegrity(SqliteConnection connection)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA integrity_check;";
            var result = Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(UiText.Main.DataRestoreInvalidBackup(result ?? ""));
        }

        private static void ValidateRequiredTables(SqliteConnection connection)
        {
            var missingTables = RequiredDatabaseTables
                .Where(tableName => !TableExists(connection, tableName))
                .ToList();
            if (missingTables.Count == 0)
                return;

            throw new InvalidDataException(UiText.Main.DataRestoreInvalidBackup(
                $"Missing tables: {string.Join(", ", missingTables)}"));
        }

        private static bool TableExists(SqliteConnection connection, string tableName)
        {
            var schemaName = "main";
            var actualTableName = tableName;
            var separatorIndex = tableName.IndexOf('.', StringComparison.Ordinal);
            if (separatorIndex > 0 && separatorIndex < tableName.Length - 1)
            {
                schemaName = tableName[..separatorIndex];
                actualTableName = tableName[(separatorIndex + 1)..];
            }

            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT COUNT(*)
                FROM {schemaName}.sqlite_master
                WHERE type = 'table'
                  AND name = $tableName;
                """;
            command.Parameters.AddWithValue("$tableName", actualTableName);
            return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
        }

        private static DateTimeOffset ParseTimestamp(string timestamp)
        {
            return DateTimeOffset.Parse(timestamp, null, System.Globalization.DateTimeStyles.RoundtripKind);
        }

        private static string BuildReadme(DateTimeOffset createdAt)
        {
            var builder = new StringBuilder();
            builder.AppendLine(UiText.Main.DataBackupReadmeTitle);
            builder.AppendLine();
            builder.AppendLine(UiText.Main.DataBackupReadmeCreatedAt(createdAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")));
            builder.AppendLine();
            builder.AppendLine(UiText.Main.DataBackupReadmePrivacyNotice);
            builder.AppendLine();
            builder.AppendLine(UiText.Main.DataBackupReadmeFileList);
            builder.AppendLine($"- {MetadataEntryName}");
            builder.AppendLine($"- {DatabaseEntryName}");
            builder.AppendLine($"- {SettingsEntryName}");
            builder.AppendLine($"- {LogsDirectoryName}/");
            return builder.ToString();
        }

        private static string BuildMetadata(DateTimeOffset createdAt)
        {
            var metadata = new DataBackupMetadata(
                SchemaVersion: 1,
                CreatedAtUtc: createdAt.ToUniversalTime(),
                CreatedAtLocal: createdAt.ToLocalTime(),
                AppVersion: typeof(DataBackupService).Assembly.GetName().Version?.ToString());

            return JsonSerializer.Serialize(metadata, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        }

        internal static DateTimeOffset? ReadMetadataCreatedAt(ZipArchive archive)
        {
            var entry = archive.GetEntry(MetadataEntryName);
            if (entry is null)
                return null;

            try
            {
                using var stream = entry.Open();
                using var metadata = JsonDocument.Parse(stream);
                var root = metadata.RootElement;
                if (!root.TryGetProperty("SchemaVersion", out var version) || !version.TryGetInt32(out var schema) || schema != 1
                    || !root.TryGetProperty("CreatedAtUtc", out var created) || created.ValueKind != JsonValueKind.String)
                    return null;
                var value = created.GetString();
                if (value is null || !(value.EndsWith('Z') || value.LastIndexOf('+') > 9 || value.LastIndexOf('-') > 9)) return null;
                return DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var at) ? at.ToUniversalTime() : null;
            }
            catch
            {
                return null;
            }
        }

        private static void WriteTextEntry(ZipArchive archive, string entryName, string content)
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, Utf8WithBom);
            writer.Write(content);
        }
    }

    internal enum DataBackupProgressStage
    {
        Preparing,
        CopyingDatabase,
        CompressingFiles,
        VerifyingBackup,
        Finalizing
    }

    internal sealed record DataBackupRestorePlan(
        bool HasDatabase,
        bool HasSettings,
        int LogCount,
        DateTimeOffset? CreatedAt,
        DataBackupRecordCounts BackupCounts,
        DataBackupDetailedComparison? DetailedComparison);

    internal sealed record DataBackupRestoreResult(IReadOnlyList<string> RestoredFiles);

    internal sealed record DataBackupRecordCounts(
        int Apps,
        int ForegroundSessions,
        int IdleSessions,
        int AppRuntimeSessions,
        int ProcessRuntimeSessions,
        int SystemEvents)
    {
        public static DataBackupRecordCounts Empty { get; } = new(0, 0, 0, 0, 0, 0);

        public int TotalUsageRecords =>
            ForegroundSessions + IdleSessions + AppRuntimeSessions + ProcessRuntimeSessions + SystemEvents;
    }

    internal sealed record DataBackupDetailedComparison(
        DataBackupTableComparison ForegroundSessions,
        DataBackupTableComparison IdleSessions,
        DataBackupTableComparison AppRuntimeSessions,
        DataBackupTableComparison ProcessRuntimeSessions,
        KeepLaterRestorePreview? KeepLaterPreview = null,
        KeepLaterRestorePreparation? Preparation = null)
    {
        public int CurrentRecordsWithoutBackupOverlap =>
            ForegroundSessions.CurrentRecordsWithoutBackupOverlap
            + IdleSessions.CurrentRecordsWithoutBackupOverlap
            + AppRuntimeSessions.CurrentRecordsWithoutBackupOverlap
            + ProcessRuntimeSessions.CurrentRecordsWithoutBackupOverlap;

        public int CurrentRecordsOverlappingBackup =>
            ForegroundSessions.CurrentRecordsOverlappingBackup
            + IdleSessions.CurrentRecordsOverlappingBackup
            + AppRuntimeSessions.CurrentRecordsOverlappingBackup
            + ProcessRuntimeSessions.CurrentRecordsOverlappingBackup;

        public int BackupRecordsWithoutCurrentOverlap =>
            ForegroundSessions.BackupRecordsWithoutCurrentOverlap
            + IdleSessions.BackupRecordsWithoutCurrentOverlap
            + AppRuntimeSessions.BackupRecordsWithoutCurrentOverlap
            + ProcessRuntimeSessions.BackupRecordsWithoutCurrentOverlap;

        public int BackupRecordsOverlappingCurrent =>
            ForegroundSessions.BackupRecordsOverlappingCurrent
            + IdleSessions.BackupRecordsOverlappingCurrent
            + AppRuntimeSessions.BackupRecordsOverlappingCurrent
            + ProcessRuntimeSessions.BackupRecordsOverlappingCurrent;
    }

    internal sealed record DataBackupTableComparison(
        string TableName,
        RestoreIntervalComparisonResult BackupBaselineCurrentCandidate,
        RestoreIntervalComparisonResult CurrentBaselineBackupCandidate)
    {
        public int CurrentRecordsWithoutBackupOverlap => BackupBaselineCurrentCandidate.ImportableCount;

        public int CurrentRecordsOverlappingBackup => BackupBaselineCurrentCandidate.ExcludedByOverlapCount;

        public int BackupRecordsWithoutCurrentOverlap => CurrentBaselineBackupCandidate.ImportableCount;

        public int BackupRecordsOverlappingCurrent => CurrentBaselineBackupCandidate.ExcludedByOverlapCount;
    }

    internal sealed record DataBackupComparisonIntervals(
        IReadOnlyList<RestoreAnalysisInterval> ForegroundSessions,
        IReadOnlyList<RestoreAnalysisInterval> IdleSessions,
        IReadOnlyList<RestoreAnalysisInterval> AppRuntimeSessions,
        IReadOnlyList<RestoreAnalysisInterval> ProcessRuntimeSessions);

    internal sealed record DataBackupMetadata(
        int SchemaVersion,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset CreatedAtLocal,
        string? AppVersion);
}
