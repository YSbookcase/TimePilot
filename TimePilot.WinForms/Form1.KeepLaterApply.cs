using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

public partial class Form1
{
    private async Task<RestoreAttemptOutcome> ApplyKeepLaterRestoreAsync(Form owner, string zip)
    {
        if (storage is null || isClosing || IsDisposed) return RestoreAttemptOutcome.Finished;
        var en = settings.UiLanguage == UiLanguage.English;
        var title = en ? "Restore with records after the backup time" : "백업 생성 시각 이후 기록 유지 복원";
        if (CenteredMessageDialog.Show(owner, en
            ? "Recording will pause while the result is built and reviewed. Applying requires another confirmation. Current settings will be kept. Continue?"
            : "결과 생성·검토가 끝날 때까지 기록을 중지합니다. 실제 적용은 다음 확인 화면에서 별도로 승인합니다. 현재 설정은 유지합니다. 계속할까요?",
            title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return RestoreAttemptOutcome.ReturnToModes;
        if (isClosing || IsDisposed || storage is null) return RestoreAttemptOutcome.Finished;
        if (IsRestoreBlockedByOtherWork(owner, title)) return RestoreAttemptOutcome.ReturnToModes;
        var sessionsEnded = false;
        var recoveryUncertain = false;
        KeepLaterPreparationCapture? capture = null;
        isRestorePreparationRunning = true;
        viewRefreshGeneration.Invalidate();
        try
        {
            using var progressForm = new OperationProgressForm(
                title,
                en ? "Pausing recording and finishing pending reads..." : "기록을 일시 중지하고 진행 중인 조회를 마무리하는 중…");
            SetExportRunning(true, en ? "Pausing recording and building restore result..." : "기록 중지 후 복원 결과 생성 중...");
            sampleTimer.Stop();
            progressForm.ShowCentered(owner);
            await Task.Delay(50);
            var deadline = DateTimeOffset.UtcNow.AddSeconds(15);
            while (isProcessRuntimeSampleRunning || isViewRefreshRunning)
            {
                if (DateTimeOffset.UtcNow > deadline) throw new TimeoutException(en ? "Background reads or process sampling are still busy. Retry later." : "백그라운드 조회 또는 프로세스 기록 처리가 아직 진행 중입니다. 나중에 다시 시도하세요.");
                await Task.Delay(50);
            }
            if (isClosing) return RestoreAttemptOutcome.Finished;
            sessionsEnded = true;
            EndCurrentTrackingSessions(DateTimeOffset.UtcNow, "keep-later-restore");
            CloseKeepLaterStorage();
            progressForm.SetStatus(en ? "Capturing copies of the backup and current records..." : "백업과 현재 기록의 작업용 복사본을 만드는 중…");
            var originalHash = await Task.Run(() => KeepLaterLiveRestore.Seal(AppDataPaths.DatabasePath));
            capture = await Task.Run(() => KeepLaterPreparationCapture.Capture(zip, AppDataPaths.DatabasePath, AppDataPaths.SettingsPath, DateTimeOffset.UtcNow));
            var appTargets = new Dictionary<long, long>();
            KeepLaterLivePackage package;
            string? externalZip = null;
            var buildProgress = new Progress<KeepLaterBuildStage>(stage =>
            {
                if (!progressForm.IsDisposed && progressForm.Visible)
                    progressForm.SetStatus(KeepLaterBuildStatus(stage, en));
            });
            while (true)
            {
                var decisions = new Dictionary<long, long>(appTargets);
                package = await Task.Run(() => KeepLaterLivePackage.Create(capture, originalHash, capture.LiveWorkingDirectory,
                    decisions, buildProgress, analysisOnly: true));
                if (isClosing) return RestoreAttemptOutcome.Finished;
                progressForm.Hide();
                // Restore decisions remain editable, but actual apply always requires a fresh confirmation.
                isExportRunning = false;
                UpdateWaitCursor();
                using var review = new KeepLaterLiveReviewForm(package, settings.UiLanguage, requestBackupChoice: true);
                var action = review.ShowDialog(owner);
                if (action == DialogResult.OK)
                {
                    externalZip = null;
                    if (review.CreateExternalBackup)
                    {
                        using var folder = new FolderBrowserDialog
                        {
                            Description = en ? "Choose a private safety-backup folder outside app storage" : "앱 저장소 외부의 개인 안전 백업 폴더를 선택하세요",
                            UseDescriptionForTitle = true
                        };
                        if (folder.ShowDialog(owner) != DialogResult.OK) return RestoreAttemptOutcome.ReturnToModes;
                        externalZip = BackupRemovalPreparation.ForCurrentApp().ValidateDestination(Path.Combine(folder.SelectedPath,
                            $"ActiveLogbook-before-restore-{DateTime.Now:yyyy-MM-dd-HHmmss}-{Guid.NewGuid():N}.zip"));
                    }
                    var backupSummary = externalZip is null
                        ? (en ? "No separate ZIP will be saved. The internal rollback copy will still be kept." : "별도 ZIP은 저장하지 않습니다. 내부 복구 사본은 남습니다.")
                        : (en ? "A safety backup ZIP will be saved before applying:\r\n" : "적용 전에 안전 백업 ZIP을 저장합니다:\r\n") + externalZip;
                    var warning = en ? "Replace current records before the backup cutoff with backup records? Current records missing from the backup will not be carried over in that period.\r\n\r\n"
                        : "백업 기준 시각 이전의 현재 기록을 백업 기록으로 교체할까요? 이 기간에 백업에 없는 현재 기록은 남지 않습니다.\r\n\r\n";
                    if (MessageBox.Show(owner, warning + backupSummary, review.Text, MessageBoxButtons.OKCancel,
                        MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return RestoreAttemptOutcome.ReturnToModes;
                    break;
                }
                if (action != DialogResult.Retry || review.AppSelection is not { } selected) return RestoreAttemptOutcome.ReturnToModes;
                appTargets[selected.CurrentId] = selected.BackupId;
                SetExportRunning(true, en ? "Recalculating restore with the selected app..." : "선택한 앱 연결로 복원 결과를 다시 계산 중...");
                progressForm.SetStatus(en ? "Recalculating with the selected app..." : "선택한 앱 연결을 반영하는 중…");
                progressForm.ShowCentered(owner);
            }
            if (isClosing) return RestoreAttemptOutcome.Finished;
            SetExportRunning(true, en ? "Building restore result..." : "복원 결과 생성 중…");
            progressForm.SetStatus(KeepLaterBuildStatus(KeepLaterBuildStage.BuildResult, en));
            progressForm.ShowCentered(owner);
            var analyzed = package;
            package = await Task.Run(() => analyzed.PrepareForApply(capture, externalZip, buildProgress));
            if (isClosing) return RestoreAttemptOutcome.Finished;
            progressForm.SetStatus(en ? "Applying the restore and reopening the database..." : "복원 결과를 적용하고 DB를 다시 여는 중…");
            await KeepLaterLiveRestore.ApplyAsync(package, AppDataPaths.DatabasePath, AppDataPaths.SettingsPath,
                () => { if (!isClosing) ReinitializeStorageAfterDataRestore(DateTimeOffset.UtcNow); return Task.CompletedTask; }, CloseKeepLaterStorage);
            progressForm.Hide();
            if (storage is not null && !isClosing) sampleTimer.Start();
            CenteredMessageDialog.Show(owner,
                (en ? "Restore completed. Current records from the backup time onward were kept." : "복원이 완료됐습니다. 백업 생성 시각부터의 현재 기록은 유지했습니다.")
                    + (externalZip is null ? "" : (en ? "\r\nSafety backup: " : "\r\n안전 백업: ") + package.SafetyPath),
                title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            recoveryUncertain = ex is KeepLaterRecoveryException;
            if (storage is not null && !isClosing) sampleTimer.Start();
            CenteredMessageDialog.Show(owner, (en ? "Restore did not complete.\r\n" : "복원을 완료하지 못했습니다.\r\n") + ex.Message,
                en ? "Restore result" : "복원 결과", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!recoveryUncertain) capture?.Dispose();
            if (sessionsEnded && storage is null && !recoveryUncertain && !isClosing)
            {
                try { ReinitializeStorageAfterDataRestore(DateTimeOffset.UtcNow, afterRestore: false); }
                catch (Exception ex)
                {
                    CloseKeepLaterStorage();
                    CenteredMessageDialog.Show(owner, (en ? "Recording could not resume. Close the app and retain safety files.\r\n" : "기록을 재개하지 못했습니다. 앱을 종료하고 안전 백업을 보존하세요.\r\n") + ex.Message,
                        "ActiveLogbook", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            if (storage is not null && !isClosing) sampleTimer.Start();
            isRestorePreparationRunning = false;
            SetExportRunning(false, null);
            viewRefreshCache.InvalidateCategoryDependentViews();
            viewRefreshGeneration.Invalidate();
            if (storage is not null && !isClosing) RefreshViews(DateTimeOffset.UtcNow);
        }
        return RestoreAttemptOutcome.Finished;
    }

    private static string KeepLaterBuildStatus(KeepLaterBuildStage stage, bool en) => (stage, en) switch
    {
        (KeepLaterBuildStage.CheckSnapshots, true) => "Checking the backup and current data copies...",
        (KeepLaterBuildStage.CheckSnapshots, false) => "백업과 현재 데이터 복사본을 검사하는 중…",
        (KeepLaterBuildStage.AnalyzeRecords, true) => "Comparing record times and app links...",
        (KeepLaterBuildStage.AnalyzeRecords, false) => "기록 시각과 앱 연결을 비교하는 중…",
        (KeepLaterBuildStage.BuildResult, true) => "Building and validating the restore result...",
        (KeepLaterBuildStage.BuildResult, false) => "복원 결과를 만들고 검증하는 중…",
        (_, true) => "Creating and verifying the safety backup ZIP...",
        _ => "안전 백업 ZIP을 만들고 검증하는 중…"
    };

    private void CloseKeepLaterStorage()
    {
        storage?.Dispose();
        storage = null;
        foregroundSessionTracker = null;
        idleSessionTracker = null;
        processRuntimeSessionTracker = null;
    }
}
