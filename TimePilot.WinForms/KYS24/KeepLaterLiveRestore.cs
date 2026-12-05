using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal sealed record KeepLaterSwapReceipt(int Version, string State, string OriginalHash, string ResultHash, string RollbackFile);
internal sealed class KeepLaterRecoveryException(string message, Exception inner) : Exception(message, inner);

internal static class KeepLaterLiveRestore
{
    private static string ReceiptPath(string db) => db + ".keep-later.json";

    // The app has already stopped all writers and disposed storage before calling this.
    public static string Seal(string database)
    {
        KeepLaterStagingBuilder.CheckReparsePoints(database);
        SqliteConnection.ClearAllPools();
        using (var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
        {
            c.Open();
            using var command = c.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=DELETE;";
            if (!string.Equals(command.ExecuteScalar() as string, "delete", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The database could not be sealed. Another writer may still be active.");
        }
        return KeepLaterStagingBuilder.Hash(KeepLaterStagingBuilder.CheckSnapshot(database));
    }

    public static async Task ApplyAsync(KeepLaterLivePackage package, string database, string settings,
        Func<Task> reopen, Action closePartialStorage)
    {
        if (package.Preparation.HasUnresolvedIssues) throw new InvalidOperationException("Unresolved restore blockers.");
        KeepLaterSwapReceipt? receipt = null;
        var swapped = false;
        var directory = Path.GetDirectoryName(database)!;
        var incoming = Path.Combine(directory, "keep-later-incoming-" + Guid.NewGuid().ToString("N") + ".db");
        using var safetyLease = package.SafetyPath.Length == 0 ? null
            : new FileStream(package.SafetyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            receipt = await Task.Run(() =>
            {
                if (safetyLease is not null)
                {
                    Require(package.SafetyPath, package.SafetyHash);
                    _ = new DataBackupService(package.DirectoryPath).InspectBackup(package.SafetyPath);
                }
                KeepLaterStagingBuilder.ValidateSnapshot(package.ResultPath);
                Require(package.ResultPath, package.ResultHash);
                Require(settings, package.SettingsHash);
                Require(KeepLaterStagingBuilder.CheckSnapshot(database), package.SourceHash);
                if (File.Exists(ReceiptPath(database))) RecoverPending(database);
                Require(database, package.SourceHash);
                var rollback = Path.GetFileName(database) + ".keep-later-rollback-" + Guid.NewGuid().ToString("N") + ".db";
                var record = new KeepLaterSwapReceipt(1, "Installing", package.SourceHash, package.ResultHash, rollback);
                File.Copy(package.ResultPath, incoming, overwrite: false);
                Require(incoming, package.ResultHash);
                Save(database, record);
                return record;
            });
            // No await between replacement and setting swapped; failure recovery also inspects the target hash.
            using (var originalLease = new FileStream(database, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                Require(database, receipt.OriginalHash);
                File.Replace(incoming, database, Path.Combine(directory, receipt.RollbackFile));
            }
            swapped = true;
            await Task.Run(() =>
            {
                Require(Path.Combine(directory, receipt.RollbackFile), receipt.OriginalHash);
                Require(database, receipt.ResultHash);
                KeepLaterStagingBuilder.ValidateSnapshot(database);
            });
            await reopen();
            Save(database, receipt with { State = "Committed" });
        }
        catch (Exception failure)
        {
            if (receipt is not null && (swapped || File.Exists(Path.Combine(directory, receipt.RollbackFile))))
            {
                try
                {
                    closePartialStorage();
                    SqliteConnection.ClearAllPools();
                    await Task.Run(() => Rollback(database, receipt));
                    await reopen();
                }
                catch (Exception recovery)
                {
                    closePartialStorage();
                    try { Save(database, receipt with { State = "RecoveryRequired" }); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                    throw new KeepLaterRecoveryException($"Restore and recovery failed. Stop using the app and retain {package.DirectoryPath} and {Path.Combine(directory, receipt.RollbackFile)}.", new AggregateException(failure, recovery));
                }
                var evidence = safetyLease is null ? Path.Combine(directory, receipt.RollbackFile) : package.SafetyPath;
                throw new InvalidOperationException($"Restore failed; the original database was restored. Recovery copy: {evidence}", failure);
            }
            if (receipt is not null)
            {
                try { Require(database, receipt.OriginalHash); Save(database, receipt with { State = "Recovered" }); }
                catch (Exception recovery) { throw new KeepLaterRecoveryException("Restore state is uncertain. Retain safety files and restart only after recovery is resolved.", new AggregateException(failure, recovery)); }
            }
            throw;
        }
        finally
        {
            try { File.Delete(incoming); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    // Call before opening storage at startup. Unknown content must never be silently overwritten.
    public static bool RecoverPending(string database)
    {
        var path = ReceiptPath(database);
        if (!File.Exists(path)) return false;
        KeepLaterStagingBuilder.CheckReparsePoints(path);
        var record = JsonSerializer.Deserialize<KeepLaterSwapReceipt>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid restore receipt.");
        var prefix = Path.GetFileName(database) + ".keep-later-rollback-";
        if (record.Version != 1 || record.RollbackFile != Path.GetFileName(record.RollbackFile)
            || !record.RollbackFile.StartsWith(prefix, StringComparison.Ordinal) || !record.RollbackFile.EndsWith(".db", StringComparison.Ordinal)
            || record.RollbackFile.Length != prefix.Length + 35)
            throw new InvalidDataException("Unsupported restore receipt. Manual recovery is required.");
        if (record.State is "Committed" or "Recovered") return false;
        if (record.State != "Installing") throw new InvalidDataException("Restore recovery needs manual review: " + path);
        var current = KeepLaterStagingBuilder.Hash(KeepLaterStagingBuilder.CheckSnapshot(database));
        if (current == record.OriginalHash) { Save(database, record with { State = "Recovered" }); return true; }
        if (current != record.ResultHash) throw new InvalidDataException("An interrupted restore has unexpected data. No data was changed. Retain " + path + " and " + Path.Combine(Path.GetDirectoryName(database)!, record.RollbackFile));
        Rollback(database, record);
        return true;
    }

    private static void Rollback(string database, KeepLaterSwapReceipt receipt)
    {
        KeepLaterStagingBuilder.CheckSnapshot(database);
        var original = Path.Combine(Path.GetDirectoryName(database)!, receipt.RollbackFile);
        Require(KeepLaterStagingBuilder.CheckSnapshot(original), receipt.OriginalHash);
        KeepLaterStagingBuilder.ValidateSnapshot(original);
        var failed = database + ".keep-later-failed-" + Guid.NewGuid().ToString("N") + ".db";
        // Copy rollback evidence so repeated recovery is possible even if reopen later fails.
        var restoring = database + ".keep-later-recover-" + Guid.NewGuid().ToString("N") + ".db";
        File.Copy(original, restoring, overwrite: false);
        try { File.Replace(restoring, database, failed); }
        finally { if (File.Exists(restoring)) File.Delete(restoring); }
        Require(database, receipt.OriginalHash);
        Save(database, receipt with { State = "Recovered" });
    }

    private static void Require(string path, string hash)
    {
        KeepLaterStagingBuilder.CheckReparsePoints(path);
        if (KeepLaterStagingBuilder.Hash(path) != hash) throw new InvalidDataException("Restore inputs changed. Capture and approve again.");
    }
    private static void Save(string database, KeepLaterSwapReceipt receipt)
    {
        var path = ReceiptPath(database);
        KeepLaterStagingBuilder.CheckReparsePoints(path);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(file, receipt);
            file.Flush(true);
        }
        File.Move(temp, path, overwrite: true);
    }
}
