namespace TimePilot.WinForms;

public partial class Form1
{
    private async Task<bool> ImportAppCategoriesAsync(Form owner)
    {
        var text = new CategoryImportText(settings.UiLanguage);
        if (!CanStartAppCategoryTransfer(owner, text.Title)) return false;
        using var file = new OpenFileDialog { DefaultExt = "json", Filter = text.ImportFilter, Title = text.Title };
        isCategoryTransferOpen = true;
        using var progress = new OperationProgressForm(text.Title, text.Analyzing);
        try
        {
            if (file.ShowDialog(owner) != DialogResult.OK) return false;
            SetExportRunning(true, text.Analyzing);
            progress.ShowCentered(owner);
            var service = new CategoryImportService(AppDataPaths.DatabasePath);
            var path = file.FileName;
            var plan = await Task.Run(() => service.Preview(path));
            progress.Close();
            SetExportRunning(false, null);
            if (isClosing || IsDisposed || owner.IsDisposed) return false;
            using var preview = new CategoryImportForm(plan, settings.UiLanguage, async (approvedPlan, backupPath, overwriteApproved) =>
            {
                var wasEnabled = sampleTimer.Enabled;
                sampleTimer.Stop();
                try
                {
                    return await Task.Run(() =>
                    {
                        if (backupPath is null)
                        {
                            service.Apply(approvedPlan, DateTimeOffset.UtcNow, overwriteApproved);
                            return (string?)null;
                        }
                        var safetyPath = BackupRemovalPreparation.ForCurrentApp().ValidateDestination(backupPath);
                        service.ApplyWithSafetyBackup(approvedPlan, new DataBackupService(), safetyPath, DateTimeOffset.UtcNow, overwriteApproved);
                        return safetyPath;
                    });
                }
                finally
                {
                    if (wasEnabled && !isClosing && !IsDisposed) sampleTimer.Start();
                }
            }, dialog => ChooseCategoryImportBackupPath(dialog, text));
            preview.ShowDialog(owner);
            if (preview.Applied)
            {
                try
                {
                    InvalidateCategoryDependentViewCaches();
                    RefreshViews(DateTimeOffset.UtcNow);
                }
                catch (Exception ex)
                {
                    if (!owner.IsDisposed)
                        CenteredMessageDialog.Show(owner, text.RefreshFailed(ex.Message), text.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            return preview.Applied;
        }
        catch (Exception ex)
        {
            if (!isClosing && !IsDisposed && !owner.IsDisposed)
                CenteredMessageDialog.Show(owner, text.Failed(ex.Message), text.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        finally
        {
            progress.Close();
            isCategoryTransferOpen = false;
            if (!IsDisposed) { SetExportRunning(false, null); ClearExportStatus(); }
        }
    }

    private string? ChooseCategoryImportBackupPath(Form owner, CategoryImportText text)
    {
        var policy = BackupRemovalPreparation.ForCurrentApp();
        using var folder = new FolderBrowserDialog
        {
            Description = text.BackupFolderPrompt,
            UseDescriptionForTitle = true,
            InitialDirectory = GetCategoryImportBackupInitialDirectory(settings.LastCategoryImportBackupDirectory,
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), policy)
        };
        if (folder.ShowDialog(owner) != DialogResult.OK) return null;
        string path;
        try
        {
            path = CreateCategoryImportBackupPath(folder.SelectedPath, policy);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            CenteredMessageDialog.Show(owner, text.BackupFolderRejected(ex.Message), text.Title,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        try
        {
            settings.RememberCategoryImportBackupDirectory(Path.GetDirectoryName(path)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"Could not remember category import backup directory: {ex}");
        }
        return path;
    }

    internal static string GetCategoryImportBackupInitialDirectory(string? remembered, string documents, BackupRemovalPreparation policy)
    {
        if (string.IsNullOrWhiteSpace(remembered) || !Path.IsPathFullyQualified(remembered) || !Directory.Exists(remembered))
            return documents;

        try
        {
            return Path.GetDirectoryName(CreateCategoryImportBackupPath(remembered, policy))!;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return documents;
        }
    }

    private static string CreateCategoryImportBackupPath(string directory, BackupRemovalPreparation policy) =>
        policy.ValidateDestination(Path.Combine(directory, $"ActiveLogbook-full-before-category-import-{Guid.NewGuid():N}.zip"));

    private bool CanStartAppCategoryTransfer(Form owner, string title)
    {
        if (storage is null || isClosing || owner.IsDisposed) return false;
        if (!isExportRunning && !isAutomaticBackupRunning && !isCategoryTransferOpen && !isBackupRemovalOpen) return true;
        CenteredMessageDialog.Show(owner, settings.UiLanguage == UiLanguage.English
            ? "Another data operation is running. Try again when it finishes."
            : "다른 데이터 작업이 진행 중입니다. 작업이 끝난 뒤 다시 시도해 주세요.", title,
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }
}
