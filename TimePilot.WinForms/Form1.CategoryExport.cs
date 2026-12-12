namespace TimePilot.WinForms;

public partial class Form1
{
    private async Task ExportAppCategoriesAsync(Form owner)
    {
        var text = new CategoryImportText(settings.UiLanguage);
        if (!CanStartAppCategoryTransfer(owner, text.ExportTitle)) return;
        using var file = new SaveFileDialog
        {
            DefaultExt = "json", AddExtension = true, Filter = text.ExportFilter, Title = text.ExportTitle,
            FileName = $"ActiveLogbook-categories-{DateTime.Now:yyyy-MM-dd-HHmmss}-{Guid.NewGuid():N}.json",
            OverwritePrompt = false
        };
        isCategoryTransferOpen = true;
        using var progress = new OperationProgressForm(text.ExportTitle, text.Exporting);
        try
        {
            if (CenteredMessageDialog.Show(owner, text.ExportWarning, text.ExportTitle, MessageBoxButtons.OKCancel,
                MessageBoxIcon.Information) != DialogResult.OK || file.ShowDialog(owner) != DialogResult.OK) return;
            SetExportRunning(true, text.Exporting);
            progress.ShowCentered(owner);
            var path = file.FileName;
            await Task.Run(() => CategoryTransferFile.Export(AppDataPaths.DatabasePath, path, DateTimeOffset.UtcNow));
            progress.Close();
            if (!isClosing && !IsDisposed && !owner.IsDisposed)
                CenteredMessageDialog.Show(owner, text.ExportCompleted(path), text.ExportTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            progress.Close();
            if (!isClosing && !IsDisposed && !owner.IsDisposed)
                CenteredMessageDialog.Show(owner, text.ExportFailed(ex.Message), text.ExportTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            progress.Close();
            isCategoryTransferOpen = false;
            if (!IsDisposed) { SetExportRunning(false, null); ClearExportStatus(); }
        }
    }
}
