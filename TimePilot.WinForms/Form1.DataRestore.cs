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

            var backupZip = dialog.FileName;
            var service = new DataBackupService();
            DataBackupRestorePlan plan;
            try
            {
                SetExportRunning(true, UiText.Main.DataRestoreAnalyzingBackup);
                using var progress = new OperationProgressForm(UiText.Main.DataRestoreTitle, UiText.Main.DataRestoreAnalyzingBackup);
                progress.ShowCentered(this);
                plan = await Task.Run(() => service.InspectBackup(backupZip));
                if (IsDisposed || isClosing) return;
                SetExportRunning(false, null);
            }
            catch (Exception ex)
            {
                if (IsDisposed || isClosing) return;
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

            var previewState = new ForegroundPreviewViewState(false, 0);
            var configuredImportDatabase = Environment.GetEnvironmentVariable(SharedImportDatabaseVariable);
            var requireSafetyBackup = IsSharedDataImportEnabled(AppDataPaths.IsDevelopmentDataDirectory,
                AppDataPaths.DatabasePath, configuredImportDatabase);
            var allowCurrentImport = requireSafetyBackup || (string.IsNullOrEmpty(configuredImportDatabase) && IsForegroundImportSandbox);
            var allowFullPreview = AppDataPaths.IsDevelopmentDataDirectory;
            using var session = new CurrentFirstForegroundPreviewSession(backupZip, AppDataPaths.DatabasePath, AppDataPaths.SettingsPath,
                includeIdle: allowFullPreview, includeProcess: allowFullPreview, includeRecorder: allowFullPreview);
            if (isClosing || IsDisposed || storage is null) return;
            using var restoreModeChoiceForm = new RestoreModeChoiceForm(settings.UiLanguage, plan, allowKeepLater: true,
                previewCurrentImport: owner => OpenImportPreviewAsync(owner), allowCurrentImport: allowCurrentImport,
                restoreFromBackup: owner => RestoreFromBackupAsync(owner, service, backupZip),
                restoreKeepLater: owner => ApplyKeepLaterRestoreAsync(owner, backupZip),
                previewCurrentImportForPeriod: allowFullPreview ? OpenPeriodPreviewAsync : null)
            {
                Icon = Icon
            };
            restoreModeChoiceForm.ShowDialog(this);

            async Task<RestoreAttemptOutcome> OpenImportPreviewAsync(Form owner, BackupImportPeriod? initialPeriod = null)
            {
                var result = await PreviewCurrentForegroundImportAsync(owner, session, previewState, allowCurrentImport,
                    allowFullPreview, requireSafetyBackup, initialPeriod);
                previewState = result.ViewState;
                return result.Outcome;
            }

            Task<RestoreAttemptOutcome> OpenPeriodPreviewAsync(Form owner)
            {
                var period = SummaryPeriodRangeForm.PickBackupImportPeriod(owner, settings.UiLanguage == UiLanguage.English,
                    plan.CreatedAt?.LocalDateTime.Date ?? DateTime.Today, session.Cached?.Preview.Binding?.Period);
                return period is null ? Task.FromResult(RestoreAttemptOutcome.ReturnToModes) : OpenImportPreviewAsync(owner, period);
            }
        }

        private async Task<RestoreAttemptOutcome> RestoreFromBackupAsync(Form owner, DataBackupService service, string backupZip)
        {
            if (isClosing || IsDisposed || storage is null) return RestoreAttemptOutcome.Finished;
            using var safetyBackupChoiceForm =
                new RestoreSafetyBackupChoiceForm(settings.UiLanguage);
            safetyBackupChoiceForm.Icon = Icon;
            if (safetyBackupChoiceForm.ShowDialog(owner) != DialogResult.OK
                || safetyBackupChoiceForm.Choice == RestoreSafetyBackupChoice.Cancel)
                return RestoreAttemptOutcome.ReturnToModes;
            if (isClosing || IsDisposed || storage is null) return RestoreAttemptOutcome.Finished;
            if (IsRestoreBlockedByOtherWork(owner, UiText.Main.DataRestoreTitle)) return RestoreAttemptOutcome.ReturnToModes;

            var now = DateTimeOffset.UtcNow;
            string? safetyBackupPath = null;
            using var progressForm = new RestoreProgressForm(settings.UiLanguage, totalSteps: 5);
            progressForm.Icon = Icon;
            progressForm.ShowCentered(owner);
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
                var result = await Task.Run(() => service.RestoreBackup(backupZip));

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
            return RestoreAttemptOutcome.Finished;
        }

        private static Task AllowUiToRenderAsync()
        {
            Application.DoEvents();
            return Task.Delay(50);
        }

        private static bool IsForegroundImportSandbox => AppDataPaths.IsDevelopmentDataDirectory
            && Environment.GetEnvironmentVariable("TIMEPILOT_ENABLE_FOREGROUND_IMPORT_TEST") == "1";

        internal const string SharedImportDatabaseVariable = "TIMEPILOT_SHARED_IMPORT_DATABASE";

        internal static bool IsSharedDataImportEnabled(bool isDevelopment, string database, string? configuredDatabase)
        {
            if (!isDevelopment || configuredDatabase is null || !Path.IsPathFullyQualified(configuredDatabase)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(database), Path.GetFullPath(configuredDatabase), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
            {
                return false;
            }
        }

        private bool IsRestoreBlockedByOtherWork(Form owner, string title)
        {
            if (!isExportRunning && !isAutomaticBackupRunning) return false;
            CenteredMessageDialog.Show(owner, settings.UiLanguage == UiLanguage.English
                ? "Another data operation is still running. Try again when it finishes."
                : "다른 데이터 작업이 진행 중입니다. 작업이 끝난 뒤 다시 시도해 주세요.", title,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        private async Task<(ForegroundPreviewViewState ViewState, RestoreAttemptOutcome Outcome)> PreviewCurrentForegroundImportAsync(Form owner,
            CurrentFirstForegroundPreviewSession session, ForegroundPreviewViewState viewState, bool allowCurrentImport,
            bool allowFullPreview, bool requireSafetyBackup, BackupImportPeriod? initialPeriod)
        {
            var language = settings.UiLanguage;
            var english = language == UiLanguage.English;
            try
            {
                SetExportRunning(true, english ? "Opening backup record import preview..." : "백업 기록 가져오기 미리보기 여는 중…");
                async Task<CapturedForegroundPreview> AnalyzeWithProgressAsync(BackupImportPeriod? period, bool refresh)
                {
                    using var progress = new OperationProgressForm(english ? "Backup record import preview" : "백업 기록 가져오기 미리보기",
                        english ? "Analyzing backup records..." : "백업 기록을 분석 중입니다…");
                    progress.ShowCentered(owner);
                    return await Task.Run(() => session.AnalyzePeriod(period, refresh));
                }
                var evidence = initialPeriod is null ? await Task.Run(() => session.Analyze())
                    : await AnalyzeWithProgressAsync(initialPeriod, refresh: false);
                var destinationPolicy = allowCurrentImport ? BackupRemovalPreparation.ForCurrentApp() : null;
                var applyDatabase = allowCurrentImport ? AppDataPaths.DatabasePath : null;
                var safetyBackupDirectory = applyDatabase is null ? null : Path.Combine(AppDataPaths.BackupDirectory, "before-import");
                while (!owner.IsDisposed && !isClosing)
                {
                    using var form = new CurrentFirstForegroundPreviewForm(evidence.Preview, english, destinationPolicy is null ? null
                        : (policy, folder) => Task.Run(() => CurrentFirstForegroundTestOutput.Create(evidence.Capture, folder, evidence.Preview, policy, destinationPolicy)),
                        viewState, reanalyze: async period =>
                        {
                            evidence = await Task.Run(() => session.AnalyzePeriod(period, refresh: true));
                            return evidence.Preview;
                        }, applyDatabase: applyDatabase, safetyBackupDirectory: safetyBackupDirectory, allowFullPreview: allowFullPreview,
                        requireSafetyBackup: requireSafetyBackup);
                    var action = form.ShowDialog(owner);
                    viewState = form.ViewState;
                    if (owner.IsDisposed || isClosing) break;
                    if (action == DialogResult.OK && applyDatabase is not null)
                    {
                        var title = english ? "Import backup records" : "백업 기록 가져오기";
                        ForegroundLiveImportResult imported;
                        try
                        {
                            imported = await ApplyCurrentForegroundImportAsync(owner, evidence, form.Policy, applyDatabase, title, english,
                                requireSafetyBackup || viewState.CreateSafetyBackup ? safetyBackupDirectory : null, requireSafetyBackup);
                        }
                        catch (ForegroundImportBackupException ex)
                        {
                            if (!owner.IsDisposed && !isClosing)
                            {
                                var detail = ex.BackupPath is { } zip
                                    ? (english ? "Import failed. The safety backup was kept:\r\n" : "가져오기에 실패했습니다. 안전 백업은 남아 있습니다.\r\n") + zip
                                    : english ? "The safety backup failed. No records were added."
                                        : "안전 백업을 만들지 못해 가져오기를 중단했습니다. 아무 기록도 추가하지 않았습니다.";
                                CenteredMessageDialog.Show(owner, detail + "\r\n\r\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }
                            continue;
                        }
                        catch (Exception ex)
                        {
                            if (!owner.IsDisposed && !isClosing)
                                CenteredMessageDialog.Show(owner, (english ? "Import could not be applied.\r\n"
                                    : "가져오기를 적용하지 못했습니다.\r\n") + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            continue;
                        }
                        if (owner.IsDisposed || isClosing) break;
                        if (!imported.ReviewRequired)
                        {
                            session.Dispose();
                            var detail = english
                                ? $"Import complete.\r\nForeground: {imported.AddedIntervals:N0}\r\nIdle: {imported.AddedIdle:N0}\r\nProcess runtime: {imported.AddedProcess:N0}\r\nActiveLogbook runtime: {imported.AddedRecorder:N0}\r\nWindows events: {imported.AddedEvents:N0}"
                                : $"가져오기를 완료했습니다.\r\n추가된 전경 앱 기록: {imported.AddedIntervals:N0}개\r\n추가된 유휴 기록: {imported.AddedIdle:N0}개\r\n추가된 프로세스 실행 기록: {imported.AddedProcess:N0}개\r\n추가된 ActiveLogbook 실행 기록: {imported.AddedRecorder:N0}개\r\n추가된 Windows 이벤트: {imported.AddedEvents:N0}개";
                            if (imported.SafetyBackupPath is { } zip)
                                detail += (english ? "\r\n\r\nSafety backup:\r\n" : "\r\n\r\n안전 백업:\r\n") + zip;
                            CenteredMessageDialog.Show(owner, detail, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return (viewState, RestoreAttemptOutcome.Finished);
                        }
                        CenteredMessageDialog.Show(owner, english ? "The import plan changed. Nothing was added. Review the updated preview."
                            : "가져오기 계획이 달라졌습니다. 아무 기록도 추가하지 않았습니다. 새 미리보기를 확인해 주세요.",
                            title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else break;
                    try { evidence = await AnalyzeWithProgressAsync(evidence.Preview.Binding?.Period, refresh: true); }
                    catch (Exception ex)
                    {
                        if (!owner.IsDisposed && !isClosing)
                            CenteredMessageDialog.Show(owner, (english ? "Reanalysis failed. Reopen the preview to try again.\r\n"
                                : "다시 분석하지 못했습니다. 미리보기를 다시 열어 주세요.\r\n") + ex.Message,
                                english ? "Backup record import preview" : "백업 기록 가져오기 미리보기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        session.Dispose();
                        break;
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
            return (viewState, RestoreAttemptOutcome.ReturnToModes);
        }

        private async Task<ForegroundLiveImportResult> ApplyCurrentForegroundImportAsync(Form owner, CapturedForegroundPreview approved,
            ForegroundOverlapPolicy policy, string database, string title, bool english, string? safetyBackupDirectory, bool requireSafetyBackup)
        {
            if (storage is null || isClosing)
                throw new InvalidOperationException(english ? "The current database is not available." : "현재 데이터베이스를 사용할 수 없습니다.");
            if (isAutomaticBackupRunning)
                throw new InvalidOperationException(english ? "Automatic backup is running. Try again when it finishes."
                    : "자동 백업이 진행 중입니다. 백업이 끝난 뒤 다시 시도해 주세요.");
            var resume = sampleTimer.Enabled;
            isRestorePreparationRunning = true;
            sampleTimer.Stop();
            ForegroundLiveImportResult result;
            try
            {
                using var progress = new OperationProgressForm(title,
                    english ? "Rechecking and adding missing records..." : "다시 확인하고 빠진 기록을 추가하는 중…");
                progress.ShowCentered(owner);
                var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
                while (isProcessRuntimeSampleRunning || isViewRefreshRunning)
                {
                    if (DateTimeOffset.UtcNow > deadline)
                        throw new TimeoutException(english ? "Background activity is still busy. Try again shortly." : "백그라운드 작업이 아직 진행 중입니다. 잠시 후 다시 시도해 주세요.");
                    await Task.Delay(50);
                }
                var backupProgress = safetyBackupDirectory is null ? null : new Progress<DataBackupProgressStage>(stage =>
                {
                    if (!progress.IsDisposed)
                        progress.SetStatus(DataOperationStatusFormatter.BuildBackupProgressStatus(stage,
                            english ? UiLanguage.English : UiLanguage.Korean));
                });
                result = await Task.Run(() => CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot,
                    database, approved.Preview, policy, safetyBackupDirectory, backupProgress, requireSafetyBackup));
            }
            finally
            {
                isRestorePreparationRunning = false;
                if (resume && storage is not null && !isClosing && !IsDisposed) sampleTimer.Start();
            }
            if ((result.AddedIntervals > 0 || result.AddedIdle > 0 || result.AddedProcess > 0 || result.AddedRecorder > 0)
                && !IsDisposed && !isClosing)
            {
                viewRefreshGeneration.Invalidate();
                viewRefreshCache.InvalidateCategoryDependentViews();
            }
            return result;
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
