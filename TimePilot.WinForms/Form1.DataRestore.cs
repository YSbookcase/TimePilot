namespace TimePilot.WinForms
{
    public partial class Form1
    {
        private async void OnRestoreDataBackupMenuItemClick(object? sender, EventArgs e)
        {
            if (isExportRunning || isAutomaticBackupRunning || storage is null)
                return;

            using var dialog = new OpenFileDialog
            {
                AddExtension = true,
                DefaultExt = "zip",
                Filter = UiText.Main.ZipFilter,
                Title = UiText.Main.DataRestoreTitle
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            var service = new DataBackupService();
            DataBackupRestorePlan plan;
            try
            {
                SetExportRunning(true, UiText.Main.DataRestoreAnalyzingBackup);
                await AllowUiToRenderAsync();
                var selectedBackupPath = dialog.FileName;
                plan = await Task.Run(() => service.InspectBackup(selectedBackupPath));
                SetExportRunning(false, null);
            }
            catch (Exception ex)
            {
                SetExportRunning(
                    false,
                    DataOperationStatusFormatter.BuildFailedStatus(UiText.Main.DataRestoreTitle));
                CenteredMessageDialog.Show(
                    this,
                    UiText.Main.DataRestoreFailed(ex.Message),
                    UiText.Main.DataRestoreTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                ClearExportStatus();
                return;
            }

            RestoreModeChoice choice;
            var previewState = new ForegroundPreviewViewState(false, 0);
            using (var session = new CurrentFirstForegroundPreviewSession(dialog.FileName, AppDataPaths.DatabasePath, AppDataPaths.SettingsPath))
            using (var restoreModeChoiceForm = new RestoreModeChoiceForm(settings.UiLanguage, plan, allowKeepLater: true,
                previewCurrentImport: async owner => { previewState = await PreviewCurrentForegroundImportAsync(owner, session, previewState); }))
            {
                restoreModeChoiceForm.Icon = Icon;
                if (restoreModeChoiceForm.ShowDialog(this) != DialogResult.OK) return;
                choice = restoreModeChoiceForm.Choice;
            }
            if (choice == RestoreModeChoice.KeepLater)
            {
                await ApplyKeepLaterRestoreAsync(dialog.FileName);
                return;
            }
            if (choice != RestoreModeChoice.FullReplace) return;

            using var safetyBackupChoiceForm =
                new RestoreSafetyBackupChoiceForm(settings.UiLanguage);
            safetyBackupChoiceForm.Icon = Icon;
            if (safetyBackupChoiceForm.ShowDialog(this) != DialogResult.OK
                || safetyBackupChoiceForm.Choice == RestoreSafetyBackupChoice.Cancel)
                return;

            var now = DateTimeOffset.UtcNow;
            string? safetyBackupPath = null;
            using var progressForm = new RestoreProgressForm(settings.UiLanguage, totalSteps: 5);
            progressForm.Icon = Icon;
            progressForm.ShowCentered(this);
            try
            {
                SetExportRunning(true, UiText.Main.DataRestorePreparing);
                progressForm.SetStep(1, UiText.Main.DataRestorePreparing);
                await AllowUiToRenderAsync();
                sampleTimer.Stop();
                EndCurrentTrackingSessions(now, "restore-data");

                if (safetyBackupChoiceForm.Choice
                    == RestoreSafetyBackupChoice.CreateSafetyBackup)
                {
                    SetExportRunning(true, UiText.Main.DataRestoreCreatingSafetyBackup);
                    progressForm.SetStep(2, UiText.Main.DataRestoreCreatingSafetyBackup);
                    await AllowUiToRenderAsync();
                    safetyBackupPath = await Task.Run(() => CreatePreRestoreSafetyBackup(service, now));
                }
                else
                {
                    progressForm.SetStep(
                        2,
                        settings.UiLanguage == UiLanguage.English
                            ? "Safety backup was not created by your choice."
                            : "사용자 선택에 따라 안전 백업은 생성되지 않았습니다.");
                    await AllowUiToRenderAsync();
                }

                storage?.Dispose();
                storage = null;

                SetExportRunning(true, UiText.Main.DataRestoreApplyingBackup);
                progressForm.SetStep(3, UiText.Main.DataRestoreApplyingBackup);
                await AllowUiToRenderAsync();
                var fileName = dialog.FileName;
                var result = await Task.Run(() => service.RestoreBackup(fileName));

                SetExportRunning(true, UiText.Main.DataRestoreRestartingSession);
                progressForm.SetStep(4, UiText.Main.DataRestoreRestartingSession);
                await AllowUiToRenderAsync();
                ReinitializeStorageAfterDataRestore(DateTimeOffset.UtcNow);

                SetExportRunning(
                    false,
                    DataOperationStatusFormatter.BuildCompletedStatus(UiText.Main.DataRestoreTitle));
                progressForm.ShowCompleted(
                    safetyBackupPath is null
                        ? UiText.Main.DataRestoreCompletedWithoutSafetyBackup(
                            result.RestoredFiles.Count)
                        : UiText.Main.DataRestoreCompleted(
                            result.RestoredFiles.Count,
                            safetyBackupPath));
                ClearExportStatus();
                await progressForm.WaitForCloseAsync();
            }
            catch (Exception ex)
            {
                TryReinitializeStorageAfterRestoreFailure();
                SetExportRunning(
                    false,
                    DataOperationStatusFormatter.BuildFailedStatus(UiText.Main.DataRestoreTitle));
                progressForm.ShowFailed(UiText.Main.DataRestoreFailed(ex.Message));
                ClearExportStatus();
                await progressForm.WaitForCloseAsync();
            }
            finally
            {
                if (!isClosing && storage is not null)
                    sampleTimer.Start();
            }
        }

        private static Task AllowUiToRenderAsync()
        {
            Application.DoEvents();
            return Task.Delay(50);
        }

        private async Task<ForegroundPreviewViewState> PreviewCurrentForegroundImportAsync(Form owner,
            CurrentFirstForegroundPreviewSession session, ForegroundPreviewViewState viewState)
        {
            var language = settings.UiLanguage;
            var english = language == UiLanguage.English;
            try
            {
                SetExportRunning(true, english ? "Opening backup record import preview..." : "백업 기록 가져오기 미리보기 여는 중…");
                var evidence = session.Cached ?? await Task.Run(() => session.Analyze());
                var destinationPolicy = AppDataPaths.IsDevelopmentDataDirectory ? BackupRemovalPreparation.ForCurrentApp() : null;
                while (!owner.IsDisposed && !isClosing)
                {
                    var shown = evidence;
                    using var form = new CurrentFirstForegroundPreviewForm(shown.Preview, english, destinationPolicy is null ? null
                        : (policy, folder) => Task.Run(() => CurrentFirstForegroundTestOutput.Create(shown.Capture, folder, shown.Preview, policy, destinationPolicy)),
                        viewState, allowRefresh: true);
                    var action = form.ShowDialog(owner);
                    viewState = form.ViewState;
                    if (action != DialogResult.Retry || owner.IsDisposed || isClosing) break;
                    try { evidence = await Task.Run(() => session.Analyze(refresh: true)); }
                    catch (Exception ex)
                    {
                        if (!owner.IsDisposed && !isClosing)
                            CenteredMessageDialog.Show(owner, (english ? "Reanalysis failed. The previous preview is still available.\r\n"
                                : "다시 분석하지 못했습니다. 이전 미리보기는 그대로 볼 수 있습니다.\r\n") + ex.Message,
                                english ? "Backup record import preview" : "백업 기록 가져오기 미리보기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!owner.IsDisposed && !isClosing)
                    CenteredMessageDialog.Show(owner, (english ? "Could not build the import preview. No data changed.\r\n" : "가져오기 미리보기를 만들지 못했습니다. 데이터는 변경하지 않았습니다.\r\n") + ex.Message,
                        english ? "Backup record import preview" : "백업 기록 가져오기 미리보기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { if (!IsDisposed) SetExportRunning(false, null); }
            return viewState;
        }

        private static string CreatePreRestoreSafetyBackup(
            DataBackupService service,
            DateTimeOffset now)
        {
            Directory.CreateDirectory(AppDataPaths.BackupDirectory);
            var fileName =
                $"ActiveLogbook-before-restore-{now.ToLocalTime():yyyy-MM-dd-HHmmss}.zip";
            var backupPath = Path.Combine(AppDataPaths.BackupDirectory, fileName);
            service.CreateBackup(backupPath, now);
            return backupPath;
        }

        private void EndCurrentTrackingSessions(
            DateTimeOffset endedAt,
            string shutdownReason)
        {
            idleSessionTracker?.EndCurrentSession(endedAt);
            foregroundSessionTracker?.EndCurrentSession(endedAt);
            lock (processRuntimeTrackingLock)
            {
                processRuntimeSessionTracker?.EndCurrentSessions(endedAt);
            }

            storage?.EndRuntimeSession(endedAt, shutdownReason);
            foregroundSessionTracker = null;
            idleSessionTracker = null;
            processRuntimeSessionTracker = null;
        }

        private void ReinitializeStorageAfterDataRestore(DateTimeOffset startedAt, bool afterRestore = true)
        {
            settings = AppSettings.LoadDefault();
            UiText.UseLanguage(settings.UiLanguage);
            ApplyUiText();
            ApplySavedTableSortState();
            ApplySavedTableColumnLayouts();
            storage = TimePilotStorage.CreateDefault();
            foregroundSessionTracker = new ForegroundSessionTracker(storage);
            idleSessionTracker = new IdleSessionTracker(storage);
            processRuntimeSessionTracker = new ProcessRuntimeSessionTracker(storage);

            var systemBootedAt = GetCurrentSystemBootedAt(startedAt);
            storage.Initialize(startedAt, systemBootedAt);
            ApplyProcessRuntimeSafeModeIfNeeded();
            UpdateDetailTrackingDisabledBanner();
            storage.BeginRuntimeSession(
                startedAt,
                systemBootedAt,
                Application.ProductVersion);
            RecordWindowsSystemEvent(
                "timepilot-start",
                afterRestore ? "ApplicationRestartedAfterRestore" : "ApplicationResumedAfterRestorePreparation");
            lastProcessRuntimeSampleAt = null;
            lastSampleTickAt = null;
            selectedRuntimeAppId = null;
            RefreshViews(startedAt);
        }

        private void TryReinitializeStorageAfterRestoreFailure()
        {
            if (storage is not null)
                return;

            try
            {
                ReinitializeStorageAfterDataRestore(DateTimeOffset.UtcNow);
            }
            catch
            {
            }
        }
    }
}
