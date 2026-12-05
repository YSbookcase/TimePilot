using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

public partial class Form1
{
    private async Task ReviewFrozenRestoreAsync(Form owner, string backupZip)
    {
        var english = settings.UiLanguage == UiLanguage.English;
        if (isExportRunning || isAutomaticBackupRunning || storage is null || isClosing) return;
        if (CenteredMessageDialog.Show(owner,
            english ? "Pause recording briefly to close current sessions and capture a snapshot? Recording will resume before review. No database will be replaced. The snapshot contains private data."
                : "현재 세션을 종료하고 스냅샷을 확보하기 위해 기록을 잠시 멈출까요? 검토 전에 기록을 재개합니다. DB는 교체하지 않습니다. 스냅샷에는 개인 데이터가 포함됩니다.",
            english ? "Snapshot verification" : "스냅샷 검증", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

        KeepLaterPreparationCapture? capture = null;
        isRestorePreparationRunning = true;
        var sessionsEnded = false;
        try
        {
            try
            {
                SetExportRunning(true, english ? "Capturing a closed snapshot..." : "기록 종료 후 스냅샷 확보 중...");
                sampleTimer.Stop();
                var deadline = DateTimeOffset.UtcNow.AddSeconds(15);
                while (isProcessRuntimeSampleRunning)
                {
                    if (DateTimeOffset.UtcNow > deadline) throw new TimeoutException(english ? "Process sampling is still busy. Retry later." : "프로세스 기록 처리가 아직 진행 중입니다. 나중에 다시 시도하세요.");
                    await Task.Delay(50);
                }
                if (isClosing) return;
                sessionsEnded = true;
                EndCurrentTrackingSessions(DateTimeOffset.UtcNow, "restore-preparation");
                storage.Dispose();
                storage = null;
                capture = await Task.Run(() => KeepLaterPreparationCapture.Capture(backupZip, AppDataPaths.DatabasePath,
                    AppDataPaths.SettingsPath, DateTimeOffset.UtcNow));
            }
            finally
            {
                if (sessionsEnded && !isClosing)
                {
                    storage?.Dispose();
                    storage = null;
                    try { ReinitializeStorageAfterDataRestore(DateTimeOffset.UtcNow, afterRestore: false); }
                    catch
                    {
                        storage?.Dispose();
                        storage = null;
                        foregroundSessionTracker = null;
                        idleSessionTracker = null;
                        processRuntimeSessionTracker = null;
                        throw;
                    }
                }
                if (!isClosing && storage is not null) sampleTimer.Start();
            }

            if (capture is null || isClosing) return;
            var preparation = await Task.Run(capture.Analyze);
            SetExportRunning(false, null);
            mainMenuController.SetDataOperationsEnabled(false);
            using var form = new KeepLaterRestorePreparationForm(preparation, settings.UiLanguage,
                async (approved, token, progress) =>
                {
                    using var folder = new FolderBrowserDialog
                    {
                        Description = english ? "Choose a private folder for the verification result and safety backup" : "검증 결과와 안전 백업을 보관할 개인 폴더 선택",
                        UseDescriptionForTitle = true,
                        ShowNewFolderButton = true
                    };
                    if (folder.ShowDialog(owner) != DialogResult.OK) throw new OperationCanceledException();
                    var parent = folder.SelectedPath;
                    return await Task.Run(() => capture.BuildWorkspace(approved, parent, token, progress));
                });
            form.ShowDialog(owner);
        }
        catch (Exception ex)
        {
            CenteredMessageDialog.Show(owner,
                (english ? "Snapshot preparation failed. No restore was applied.\r\n" : "스냅샷 준비 실패. 복원은 적용하지 않았습니다.\r\n")
                + (storage is null ? (english ? "Recording could not resume. Close and reopen the app.\r\n" : "기록을 재개하지 못했습니다. 앱을 종료 후 다시 실행하세요.\r\n") : "") + ex.Message,
                english ? "Snapshot verification" : "스냅샷 검증", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            capture?.Dispose();
            isRestorePreparationRunning = false;
            SetExportRunning(false, null);
        }
    }
}
