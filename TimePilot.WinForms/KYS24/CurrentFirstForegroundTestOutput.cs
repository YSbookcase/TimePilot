using System.Text.Json;
using System.Text.Json.Nodes;

namespace TimePilot.WinForms.KYS24;

internal sealed record ForegroundImportTestOutput(string DirectoryPath, ForegroundImportOutput Database);

internal static class CurrentFirstForegroundTestOutput
{
    public static ForegroundImportTestOutput Create(KeepLaterPreparationCapture capture, string parent,
        CurrentFirstForegroundPreview preview, ForegroundOverlapPolicy policy, BackupRemovalPreparation destinationPolicy)
    {
        if (!Path.IsPathFullyQualified(parent) || !Directory.Exists(parent))
            throw new ArgumentException("Choose an existing absolute output folder.", nameof(parent));
        var root = Path.Combine(Path.GetFullPath(parent), $"ActiveLogbook-import-test-{Guid.NewGuid():N}");
        var db = destinationPolicy.ValidateExternalFilePath(Path.Combine(root, "timepilot.db"), ".db");
        _ = new BackupRemovalPreparation(capture.LiveWorkingDirectory).ValidateExternalFilePath(db, ".db");
        var settings = Path.Combine(root, "settings.json");
        AppSettings.ValidateSettingsFile(capture.SettingsSnapshot);
        var testSettings = JsonNode.Parse(File.ReadAllText(capture.SettingsSnapshot))!.AsObject();
        // Launching the disposable copy must not write to the original automatic-backup folder.
        testSettings[nameof(AppSettings.AutomaticBackupEnabled)] = false;
        if (Path.Exists(root)) throw new IOException("The test folder already exists.");
        Directory.CreateDirectory(root);
        var ownsSettings = false;
        try
        {
            using (var target = new FileStream(settings, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsSettings = true;
                JsonSerializer.Serialize(target, testSettings);
            }
            var output = CurrentFirstForegroundStaging.Build(capture.BackupSnapshot, capture.CurrentSnapshot, db, preview, policy);
            return new(root, output);
        }
        catch
        {
            if (ownsSettings)
                try { File.Delete(settings); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            try { Directory.Delete(root, recursive: false); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }
}
