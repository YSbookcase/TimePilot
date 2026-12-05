using System.Globalization;

namespace TimePilot.WinForms.KYS24
{
    internal sealed class AutomaticBackupService
    {
        internal const string FileNamePrefix = "ActiveLogbook-auto-backup-";
        private const string FileNameTimestampFormat = "yyyy-MM-dd-HHmmss";

        private readonly string _dataDirectory;

        public AutomaticBackupService()
            : this(AppDataPaths.DataDirectory)
        {
        }

        internal AutomaticBackupService(string dataDirectory)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
                throw new ArgumentException("The data directory is required.", nameof(dataDirectory));

            _dataDirectory = Path.GetFullPath(dataDirectory);
        }

        public AutomaticBackupResult CreateIfDue(
            string backupDirectory,
            int retentionCount,
            DateTimeOffset now,
            DateTimeOffset? lastSuccessAt)
        {
            if (string.IsNullOrWhiteSpace(backupDirectory))
                throw new ArgumentException("The backup directory is required.", nameof(backupDirectory));

            var databasePath = Path.Combine(_dataDirectory, "timepilot.db");
            if (!File.Exists(databasePath))
                return new AutomaticBackupResult(AutomaticBackupResultKind.SkippedNoDatabase, null, 0);

            var targetDirectory = Path.GetFullPath(backupDirectory);
            if (IsSameOrChildPath(targetDirectory, _dataDirectory))
            {
                throw new InvalidOperationException(
                    UiText.Preferences.AutomaticBackupFolderMustBeExternal);
            }

            var keepCount = Math.Max(1, retentionCount);
            var databaseLastWriteAt = new DateTimeOffset(File.GetLastWriteTimeUtc(databasePath), TimeSpan.Zero);
            if (lastSuccessAt is { } previousSuccess)
            {
                if (databaseLastWriteAt <= previousSuccess.ToUniversalTime())
                {
                    return new AutomaticBackupResult(
                        AutomaticBackupResultKind.SkippedUnchanged,
                        null,
                        TrimIfDirectoryExists(targetDirectory, keepCount));
                }

                if (previousSuccess.ToLocalTime().Date == now.ToLocalTime().Date)
                {
                    return new AutomaticBackupResult(
                        AutomaticBackupResultKind.SkippedAlreadyCreatedToday,
                        null,
                        TrimIfDirectoryExists(targetDirectory, keepCount));
                }
            }

            Directory.CreateDirectory(targetDirectory);
            var timestamp = now.ToLocalTime().ToString(FileNameTimestampFormat, CultureInfo.InvariantCulture);
            var backupPath = Path.Combine(
                targetDirectory,
                $"{FileNamePrefix}{timestamp}.zip");

            var backupService = new DataBackupService(_dataDirectory);
            backupService.CreateBackup(backupPath, now, overwrite: false, requireDatabase: true);
            var deletedCount = ApplyRetentionPolicy(targetDirectory, keepCount, backupPath);
            return new AutomaticBackupResult(AutomaticBackupResultKind.Created, backupPath, deletedCount);
        }

        private static int TrimIfDirectoryExists(string backupDirectory, int keepCount)
        {
            if (!Directory.Exists(backupDirectory))
                return 0;

            return ApplyRetentionPolicy(backupDirectory, keepCount);
        }

        private static bool IsSameOrChildPath(string candidatePath, string parentPath)
        {
            var normalizedCandidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidatePath));
            var normalizedParent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parentPath));
            return normalizedCandidate.Equals(normalizedParent, StringComparison.OrdinalIgnoreCase)
                || normalizedCandidate.StartsWith(
                    normalizedParent + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static int ApplyRetentionPolicy(string backupDirectory, int keepCount, string? createdBackupPath = null)
        {
            var automaticBackups = Directory
                .EnumerateFiles(backupDirectory, $"{FileNamePrefix}*.zip", SearchOption.TopDirectoryOnly)
                .Select(path => (Path: path, Timestamp: GetAutomaticBackupTimestamp(path)))
                .Where(backup => backup.Timestamp.HasValue)
                .OrderByDescending(backup => string.Equals(backup.Path, createdBackupPath, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(backup => backup.Timestamp)
                .ThenByDescending(backup => backup.Path, StringComparer.OrdinalIgnoreCase)
                .Select(backup => new FileInfo(backup.Path))
                .ToList();
            var deletedCount = 0;
            foreach (var oldBackup in automaticBackups.Skip(keepCount))
            {
                try
                {
                    oldBackup.Delete();
                    deletedCount++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    continue;
                }
            }

            return deletedCount;
        }

        private static DateTime? GetAutomaticBackupTimestamp(string path)
        {
            var fileName = Path.GetFileNameWithoutExtension(path);
            if (!Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase)
                || !fileName.StartsWith(FileNamePrefix, StringComparison.OrdinalIgnoreCase)
                || fileName.Length != FileNamePrefix.Length + FileNameTimestampFormat.Length)
                return null;
            return DateTime.TryParseExact(
                fileName.AsSpan(FileNamePrefix.Length),
                FileNameTimestampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed) ? parsed : null;
        }
    }

    internal enum AutomaticBackupResultKind
    {
        Created,
        SkippedNoDatabase,
        SkippedUnchanged,
        SkippedAlreadyCreatedToday
    }

    internal sealed record AutomaticBackupResult(
        AutomaticBackupResultKind Kind,
        string? BackupPath,
        int DeletedBackupCount);
}
