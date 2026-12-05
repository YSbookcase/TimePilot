using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

// Owns temporary frozen evidence only. Apply callers pause recording; read-only previews may use the SQLite online snapshot.
internal sealed class KeepLaterPreparationCapture : IDisposable
{
    private readonly string root;
    private readonly DateTimeOffset? referenceAt;
    private readonly DateTimeOffset observedAt;
    private readonly bool backupHasSettings;
    private bool disposed;
    private string Backup => Path.Combine(root, "backup.db");
    private string Current => Path.Combine(root, "current.db");
    private string Settings => Path.Combine(root, "settings.json");
    internal string BackupSnapshot => Backup;
    internal string CurrentSnapshot => Current;
    internal string SettingsSnapshot => Settings;
    internal DateTimeOffset? ReferenceAt => referenceAt;
    internal DateTimeOffset ObservedAt => observedAt;
    internal string LiveWorkingDirectory => root;
    internal KeepLaterNormalizedEvidence? NormalizedEvidence { get; set; }

    private KeepLaterPreparationCapture(string root, DateTimeOffset? referenceAt, DateTimeOffset observedAt, bool backupHasSettings)
    {
        this.root = root;
        this.referenceAt = referenceAt;
        this.observedAt = observedAt;
        this.backupHasSettings = backupHasSettings;
    }

    public static KeepLaterPreparationCapture Capture(string backupZip, string currentDatabase, string currentSettings,
        DateTimeOffset observedAt, bool allowMissingCurrentSettings = false)
    {
        using var archive = ZipFile.OpenRead(backupZip);
        foreach (var name in new[] { "timepilot.db", "metadata.json", "settings.json" })
            if (archive.Entries.Count(e => e.FullName == name) > 1) throw new InvalidDataException("Duplicate backup entries.");
        var database = archive.GetEntry("timepilot.db") ?? throw new InvalidDataException("Missing backup database.");
        var root = Path.Combine(Path.GetTempPath(), "ActiveLogbook-preparation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var capture = new KeepLaterPreparationCapture(root, DataBackupService.ReadMetadataCreatedAt(archive), observedAt,
            archive.GetEntry("settings.json") is not null);
        try
        {
            database.ExtractToFile(capture.Backup, overwrite: false);
            DataBackupService.CreateDatabaseSnapshot(currentDatabase, capture.Current);
            try
            {
                using var settingsLease = new FileStream(currentSettings, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var target = new FileStream(capture.Settings, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                settingsLease.CopyTo(target);
            }
            catch (FileNotFoundException) when (allowMissingCurrentSettings)
            {
                File.WriteAllText(capture.Settings, "{}");
            }
            return capture;
        }
        catch { capture.Dispose(); throw; }
    }

    public KeepLaterRestorePreparation Analyze()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        using var backup = Open(Backup);
        using var current = Open(Current);
        var preview = KeepLaterRestorePreviewReader.Read(backup, current, referenceAt, observedAt);
        CategoryImportState? backupState = null, currentState = null;
        try { backupState = CategoryImportService.ReadState(backup); currentState = CategoryImportService.ReadState(current); }
        catch (Exception ex) when (ex is SqliteException or InvalidDataException) { }
        return KeepLaterRestorePreparation.Build(preview, backupState, currentState,
            KeepLaterStagingBuilder.Hash(Backup), KeepLaterStagingBuilder.Hash(Current), backupHasSettings: backupHasSettings);
    }

    public string BuildWorkspace(KeepLaterRestorePreparation approved, string parent, CancellationToken token,
        IProgress<RestoreWorkspaceState>? progress = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return KeepLaterRestoreWorkspace.Prepare(Backup, Current, Settings, parent, approved, DateTimeOffset.UtcNow, token, progress);
    }

    private static SqliteConnection Open(string path)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString());
        try { c.Open(); return c; }
        catch { c.Dispose(); throw; }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        // Exact owned files only; never recurse through a user-selected directory.
        foreach (var path in new[] { Backup, Current, Settings, Path.Combine(root, "normalized-backup.db"),
            Path.Combine(root, "normalized-current.db"), Path.Combine(root, "result.db"), Path.Combine(root, "policy.json"),
            Path.Combine(root, "original", "timepilot.db"), Path.Combine(root, "original", "settings.json") })
            foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
                try { File.Delete(path + suffix); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        try { Directory.Delete(Path.Combine(root, "original"), recursive: false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        try { Directory.Delete(root, recursive: false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
