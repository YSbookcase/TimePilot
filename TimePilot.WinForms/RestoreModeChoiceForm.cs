using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms
{
    internal sealed class RestoreModeChoiceForm : Form
    {
        private readonly bool isEnglish;
        private readonly UiLanguage language;
        private readonly Func<IProgress<RestoreAnalysisProgress>, DataBackupDetailedComparison?>? detailedComparisonLoader;
        private readonly Func<bool> confirmReanalysis;
        private readonly Func<Form, Task>? prepareFrozen;
        private readonly Func<Form, Task<RestoreAttemptOutcome>>? previewCurrentImport;
        private readonly Func<Form, Task<RestoreAttemptOutcome>>? previewCurrentImportForPeriod;
        private readonly Func<Form, Task<RestoreAttemptOutcome>>? restoreFromBackup;
        private readonly Func<Form, Task<RestoreAttemptOutcome>>? restoreKeepLater;
        private readonly Button frozenPreparationButton = new();
        private bool isPreparingFrozen;
        private readonly bool allowKeepLater;
        private readonly bool allowCurrentImport;
        private bool CanSelectImportPreview => previewCurrentImport is not null && (allowCurrentImport || previewCurrentImportForPeriod is not null);
        private RestoreModeChoice selectedMode = RestoreModeChoice.FullReplace;
        private readonly List<RadioButton> modeButtons = new();
        private readonly Label restoreWarning = new();
        private DataBackupRestorePlan plan;
        private readonly Label planLabel = new();
        private Label? keepLaterDescriptionLabel;
        private Label? importBackupDescriptionLabel;
        private readonly Button detailedAnalysisButton = new();
        private readonly Button keepLaterPreviewButton = new();
        private readonly Button continueButton = new();
        private readonly Button periodPreviewButton = new() { Name = "previewCurrentImportForPeriod", AutoSize = true, Visible = false };
        private readonly Button cancelButton = new();
        private readonly Label analysisStatusLabel = new();
        private readonly ProgressBar analysisProgressBar = new();
        private bool detailedAnalysisAttempted;
        private bool isAnalyzing;
        private bool isConfirmingReanalysis;
        private int analysisGeneration;

        public RestoreModeChoiceForm(
            UiLanguage language,
            DataBackupRestorePlan plan,
            Func<IProgress<RestoreAnalysisProgress>, DataBackupDetailedComparison?>? detailedComparisonLoader = null,
            Func<bool>? confirmReanalysis = null,
            Func<Form, Task>? prepareFrozen = null,
            bool allowKeepLater = false, Func<Form, Task<RestoreAttemptOutcome>>? previewCurrentImport = null, bool allowCurrentImport = false,
            Func<Form, Task<RestoreAttemptOutcome>>? restoreFromBackup = null,
            Func<Form, Task<RestoreAttemptOutcome>>? restoreKeepLater = null,
            Func<Form, Task<RestoreAttemptOutcome>>? previewCurrentImportForPeriod = null)
        {
            isEnglish = language == UiLanguage.English;
            this.language = language;
            this.plan = plan;
            this.prepareFrozen = prepareFrozen;
            this.previewCurrentImport = previewCurrentImport;
            this.previewCurrentImportForPeriod = previewCurrentImportForPeriod;
            this.restoreFromBackup = restoreFromBackup;
            this.restoreKeepLater = restoreKeepLater;
            this.allowKeepLater = allowKeepLater;
            this.allowCurrentImport = allowCurrentImport && previewCurrentImport is not null;
            if (allowKeepLater || CanSelectImportPreview) selectedMode = RestoreModeChoice.Cancel;
            this.detailedComparisonLoader = detailedComparisonLoader;
            this.confirmReanalysis = confirmReanalysis ?? (() => CenteredMessageDialog.Show(this,
                isEnglish
                    ? "Analysis results already exist. Run the analysis again? Results will be refreshed and this may take time. No data will be restored."
                    : "이미 분석한 결과가 있습니다. 다시 분석할까요? 결과를 새로 계산하며 시간이 걸릴 수 있습니다. 데이터 복원은 실행하지 않습니다.",
                isEnglish ? "Confirm reanalysis" : "재분석 확인", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK);
            InitializeComponent();
        }

        public RestoreModeChoice Choice { get; private set; } = RestoreModeChoice.Cancel;

        private void InitializeComponent()
        {
            SuspendLayout();

            Text = isEnglish ? "Choose restore method" : "복원 방식 선택";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            var showImportShortcut = previewCurrentImport is not null && !CanSelectImportPreview;
            var hasPreviewAction = prepareFrozen is not null || showImportShortcut;
            ClientSize = new Size(760, hasPreviewAction ? 710 : 670);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(18)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, hasPreviewAction ? 104 : 64));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var titleLabel = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font(Font, FontStyle.Bold),
                Text = isEnglish ? "Select how to apply this backup." : "이 백업을 어떻게 적용할지 선택하세요."
            };

            planLabel.AutoSize = false;
            planLabel.Dock = DockStyle.Top;
            planLabel.Height = 120;
            planLabel.Text = BuildPlanText();

            var modesPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            modesPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            modesPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            modesPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            modesPanel.Controls.Add(CreateModePanel(
                UiText.Main.DataRestoreTitleFor(language),
                isEnglish
                    ? "Replace the current database. Records, apps, and category changes made after the backup may be lost. If the backup includes settings, it also replaces your current settings."
                    : "현재 데이터베이스를 백업으로 대체합니다. 백업 이후에 쌓인 기록과 앱·분류 변경은 사라질 수 있습니다. 백업에 설정이 있으면 현재 설정도 대체됩니다.",
                enabled: true,
                selected: selectedMode == RestoreModeChoice.FullReplace,
                descriptionLabel: out _, mode: RestoreModeChoice.FullReplace), 0, 0);
            modesPanel.Controls.Add(CreateModePanel(
                isEnglish ? "Restore backup and keep records after the backup time" : "백업으로 복원하되 백업 생성 시각 이후 기록 유지",
                BuildKeepLaterRecordsDescription(),
                enabled: allowKeepLater,
                selected: false,
                descriptionLabel: out var keepDescription, mode: RestoreModeChoice.KeepLater), 0, 1);
            keepLaterDescriptionLabel = keepDescription;
            modesPanel.Controls.Add(CreateModePanel(
                CanSelectImportPreview && !allowCurrentImport
                    ? (isEnglish ? "Preview backup record import (read-only)" : "백업 기록 가져오기 미리보기 (읽기 전용)")
                    : (isEnglish ? "Import backup records into current data" : "현재 데이터에 백업 기록 가져오기"),
                BuildImportBackupRecordsDescription(),
                enabled: CanSelectImportPreview,
                selected: false,
                descriptionLabel: out var importDescription, mode: RestoreModeChoice.CurrentImport), 0, 2);
            importBackupDescriptionLabel = importDescription;

            restoreWarning.AutoSize = false;
            restoreWarning.Dock = DockStyle.Fill;
            restoreWarning.Name = "fullRestoreWarning";
            restoreWarning.Text = selectedMode == RestoreModeChoice.Cancel
                ? (isEnglish ? "Select a restore method." : "복원 방식을 선택하세요.") : UiText.Main.DataRestoreWarningFor(language);

            var buttonPanel = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            continueButton.Name = "continueFullRestore";
            continueButton.Text = selectedMode == RestoreModeChoice.Cancel
                ? (isEnglish ? "Continue" : "계속") : RestoreFromBackupButtonText;
            continueButton.Enabled = selectedMode != RestoreModeChoice.Cancel;
            continueButton.AutoSize = true;
            continueButton.Click += async (_, _) => await ContinueSelectedModeAsync();
            periodPreviewButton.Text = isEnglish ? "Preview selected dates..." : "기간 지정 미리보기…";
            periodPreviewButton.Click += async (_, _) => await PreviewCurrentImportForPeriodAsync();

            cancelButton.Text = isEnglish ? "Cancel" : "취소";
            cancelButton.Name = "cancelRestore";
            cancelButton.Width = 84;
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Click += (_, _) => Choice = RestoreModeChoice.Cancel;

            detailedAnalysisButton.Text = AnalysisButtonText();
            detailedAnalysisButton.Name = "analyzeRestore";
            detailedAnalysisButton.AutoSize = true;
            detailedAnalysisButton.Enabled = detailedComparisonLoader is not null;
            detailedAnalysisButton.Click += OnDetailedAnalysisButtonClick;
            keepLaterPreviewButton.Name = "keepLaterPreview";
            keepLaterPreviewButton.Text = isEnglish ? "Keep-later preview" : "이후 기록 유지 미리보기";
            keepLaterPreviewButton.AutoSize = true;
            keepLaterPreviewButton.Enabled = plan.DetailedComparison?.KeepLaterPreview is not null;
            keepLaterPreviewButton.Click += (_, _) =>
            {
                if (plan.DetailedComparison?.KeepLaterPreview is not { } preview) return;
                using var form = new KeepLaterRestorePreviewForm(preview, language, plan.DetailedComparison.Preparation);
                form.ShowDialog(this);
            };

            buttonPanel.Controls.Add(cancelButton);
            buttonPanel.Controls.Add(continueButton);
            buttonPanel.Controls.Add(periodPreviewButton);
            buttonPanel.Controls.Add(detailedAnalysisButton);
            buttonPanel.Controls.Add(keepLaterPreviewButton);
            if (allowKeepLater && detailedComparisonLoader is null)
                detailedAnalysisButton.Visible = keepLaterPreviewButton.Visible = false;

            AcceptButton = prepareFrozen is null && !allowKeepLater && !CanSelectImportPreview ? continueButton : cancelButton;
            if (prepareFrozen is not null || allowKeepLater || CanSelectImportPreview) Shown += (_, _) => cancelButton.Focus();
            CancelButton = cancelButton;

            root.Controls.Add(titleLabel, 0, 0);
            root.Controls.Add(planLabel, 0, 1);
            root.Controls.Add(modesPanel, 0, 2);
            root.Controls.Add(restoreWarning, 0, 3);
            var analysisPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            analysisPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            analysisPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            analysisPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            analysisPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, hasPreviewAction ? 36 : 0));
            analysisStatusLabel.Name = "restoreAnalysisStatus";
            analysisStatusLabel.Dock = DockStyle.Fill;
            analysisStatusLabel.Text = allowKeepLater && detailedComparisonLoader is null ? "" : isEnglish
                ? "Select Detailed analysis to compare records. No data will be changed." : "상세 분석을 누르면 기록을 비교합니다. 데이터는 변경하지 않습니다.";
            analysisProgressBar.Name = "restoreAnalysisProgress";
            analysisProgressBar.Dock = DockStyle.Fill;
            analysisProgressBar.Style = ProgressBarStyle.Marquee;
            analysisProgressBar.MarqueeAnimationSpeed = 30;
            analysisProgressBar.Visible = false;
            analysisPanel.Controls.Add(analysisStatusLabel, 0, 0);
            analysisPanel.Controls.Add(analysisProgressBar, 0, 1);
            if (hasPreviewAction)
            {
                var import = showImportShortcut;
                frozenPreparationButton.Name = import ? "previewCurrentImport" : "prepareFrozenRestore";
                frozenPreparationButton.Text = import ? (isEnglish ? "Preview backup record import..." : "백업 기록 가져오기 미리보기…")
                    : (isEnglish ? "Capture snapshot for verification..." : "기록 일시 중지 후 검증용 스냅샷 확보...");
                frozenPreparationButton.AutoSize = true;
                frozenPreparationButton.Click += async (_, _) => { if (import) await PreviewCurrentImportAsync(); else await PrepareFrozenAsync(); };
                analysisPanel.Controls.Add(frozenPreparationButton, 0, 2);
            }
            root.Controls.Add(analysisPanel, 0, 4);
            root.Controls.Add(buttonPanel, 0, 5);
            Controls.Add(root);

            ResumeLayout(false);
        }

        private Panel CreateModePanel(
            string title,
            string description,
            bool enabled,
            bool selected,
            out Label descriptionLabel,
            RestoreModeChoice? mode = null)
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
                Enabled = enabled
            };

            var radioButton = new RadioButton
            {
                AutoSize = true,
                Checked = selected,
                Enabled = enabled,
                Text = title,
                Font = new Font(Font, FontStyle.Bold),
                Location = new Point(8, 8)
            };
            if (mode is { } value)
            {
                radioButton.Name = "restoreMode" + value;
                modeButtons.Add(radioButton);
                radioButton.CheckedChanged += (_, _) =>
                {
                    if (!radioButton.Checked) return;
                    selectedMode = value;
                    foreach (var other in modeButtons) if (other != radioButton) other.Checked = false;
                    continueButton.Text = value switch
                    {
                        RestoreModeChoice.KeepLater => isEnglish ? "Analyze restore" : "복원 분석",
                        RestoreModeChoice.CurrentImport => isEnglish ? "Open import preview" : "가져오기 미리보기",
                        _ => RestoreFromBackupButtonText
                    };
                    restoreWarning.Text = value switch
                    {
                        RestoreModeChoice.KeepLater => isEnglish
                            ? "Large backups may take time to analyze and apply. Recording pauses during analysis and review. Current settings are kept."
                            : "기록이 많은 백업은 분석과 적용에 시간이 걸릴 수 있습니다. 분석·검토 중 기록을 일시 중지하며 현재 설정은 유지합니다.",
                        RestoreModeChoice.CurrentImport => !allowCurrentImport
                            ? (isEnglish ? "Preview only. Your database and settings will not be changed."
                                : "미리보기 전용입니다. 현재 데이터와 설정은 변경하지 않습니다.")
                            : (isEnglish ? "For large backups, review the dates you need first. Previewing does not change data; importing requires confirmation."
                                : "기록이 많은 백업은 필요한 기간부터 지정해 검토하세요. 미리보기는 데이터를 바꾸지 않으며, 실제 가져오기는 별도로 확인합니다."),
                        _ => UiText.Main.DataRestoreWarningFor(language)
                    };
                    continueButton.Enabled = !isAnalyzing && !isPreparingFrozen && !isConfirmingReanalysis;
                    periodPreviewButton.Visible = value == RestoreModeChoice.CurrentImport && previewCurrentImportForPeriod is not null;
                    periodPreviewButton.Enabled = continueButton.Enabled;
                };
            }

            descriptionLabel = new Label
            {
                AutoSize = false,
                Enabled = enabled,
                Location = new Point(30, 34),
                Size = new Size(640, 44),
                Text = description
            };

            panel.Controls.Add(radioButton);
            panel.Controls.Add(descriptionLabel);
            return panel;
        }

        private string RestoreFromBackupButtonText => isEnglish ? "Continue restore" : "복원 계속";

        private string BuildPlanText()
        {
            var backupCounts = plan.BackupCounts;
            if (isEnglish)
            {
                var createdAt = plan.CreatedAt is { } value
                    ? $"\nBackup created at: {value.ToLocalTime():yyyy-MM-dd HH:mm:ss}"
                    : "";

                return $"This backup includes the usage database{(plan.HasSettings ? ", settings" : "")}{(plan.LogCount > 0 ? $", and {plan.LogCount} log file(s)" : "")}."
                    + createdAt
                    + $"\nBackup records: usage records {backupCounts.TotalUsageRecords:N0}, apps {backupCounts.Apps:N0}"
                    + BuildDetailedComparisonText();
            }
            else
            {
                var createdAt = plan.CreatedAt is { } value
                    ? $"\n백업 생성 시각: {value.ToLocalTime():yyyy-MM-dd HH:mm:ss}"
                    : "";

                return $"이 백업에는 사용 기록 데이터베이스{(plan.HasSettings ? ", 설정" : "")}{(plan.LogCount > 0 ? $", 로그 {plan.LogCount}개" : "")}가 포함되어 있습니다."
                    + createdAt
                    + $"\n백업 기록: 사용 기록 {backupCounts.TotalUsageRecords:N0}개, 앱 {backupCounts.Apps:N0}개"
                    + BuildDetailedComparisonText();
            }
        }

        private string BuildDetailedComparisonText()
        {
            if (plan.DetailedComparison is not { } comparison)
            {
                if (allowKeepLater && detailedComparisonLoader is null) return "";
                if (detailedAnalysisAttempted)
                {
                    return isEnglish
                        ? "\nCurrent-data comparison is unavailable. The backup file itself was validated."
                        : "\n현재 데이터와의 비교는 사용할 수 없습니다. 백업 파일 자체 검증은 완료했습니다.";
                }

                return isEnglish
                    ? "\nDetailed analysis is for checking future merge/import restore options."
                    : "\n상세 분석은 향후 병합/가져오기 복원 판단용 참고 정보입니다.";
            }

            return isEnglish
                ? $"\nOverlap comparison only (not a cutoff restore plan): current nonoverlap {comparison.CurrentRecordsWithoutBackupOverlap:N0}, backup nonoverlap {comparison.BackupRecordsWithoutCurrentOverlap:N0}."
                : $"\n겹침 비교 참고(기준 시각 복원 계획 아님): 현재 비겹침 {comparison.CurrentRecordsWithoutBackupOverlap:N0}개, 백업 비겹침 {comparison.BackupRecordsWithoutCurrentOverlap:N0}개.";
        }

        private string BuildKeepLaterRecordsDescription()
        {
            if (allowKeepLater) return isEnglish
                ? "Use backup records before the backup creation time. Keep current records from that time onward, and keep current settings."
                : "백업 생성 시각 전의 기록은 백업 내용으로 교체합니다. 그 시각부터의 현재 기록과 현재 설정은 유지합니다.";
            if (plan.DetailedComparison?.KeepLaterPreview is { } preview)
            {
                if (preview.ReferenceAt is null)
                    return isEnglish ? "Preview only. No reference time could be determined; review the preview. Applying is not supported."
                        : "기준 시각을 결정할 수 없습니다. 미리보기를 검토하세요. 적용은 아직 지원하지 않습니다.";
                return isEnglish
                    ? $"Preview only; applying is not supported. Current before/after-reference candidates: {preview.CurrentBefore}/{preview.CurrentAfter}; crossing/open records require review."
                    : $"미리보기만 제공하며 적용은 아직 지원하지 않습니다. 현재 기준 이전/이후 후보 {preview.CurrentBefore}/{preview.CurrentAfter}개. 경계·진행 중 기록은 검토가 필요합니다.";
            }
            if (plan.DetailedComparison is not { } comparison)
            {
                return isEnglish
                    ? "Planned later. This needs merge policy decisions before it can be enabled."
                    : "향후 지원 예정입니다. 병합 정책 결정이 먼저 필요합니다.";
            }

            return isEnglish
                ? $"Planned later. Current records without backup overlap: {comparison.CurrentRecordsWithoutBackupOverlap:N0}; overlapping current records: {comparison.CurrentRecordsOverlappingBackup:N0}."
                : $"향후 지원 예정입니다. 백업과 겹치지 않는 현재 기록 {comparison.CurrentRecordsWithoutBackupOverlap:N0}개, 겹치는 현재 기록 {comparison.CurrentRecordsOverlappingBackup:N0}개.";
        }

        private string BuildImportBackupRecordsDescription()
        {
            if (allowCurrentImport) return isEnglish
                ? "Keep your current database and settings. Review which missing backup records can be added before applying."
                : "현재 데이터베이스와 설정은 유지합니다. 백업에서 빠진 기록 중 추가할 수 있는 내용을 먼저 확인합니다.";
            if (CanSelectImportPreview) return isEnglish
                ? "Compare backup records with current data for all record types. Applying is not available."
                : "전경·유휴·프로세스·앱 실행 및 Windows 이벤트를 현재 데이터와 비교합니다. 실제 적용은 하지 않습니다.";
            if (previewCurrentImport is not null) return isEnglish
                ? "Preview which foreground records could be imported while keeping current data. Applying is not available."
                : "현재 데이터를 유지하면서 가져올 수 있는 전경 앱 기록을 미리 봅니다. 실제 적용은 아직 지원하지 않습니다.";
            if (plan.DetailedComparison is not { } comparison)
            {
                return isEnglish
                    ? "Planned later. This keeps current settings and imports records using current data as the base."
                    : "향후 지원 예정입니다. 현재 설정을 유지하고 현재 데이터를 기준으로 백업 기록을 가져오는 방식입니다.";
            }

            return isEnglish
                ? $"Planned later. Backup records without current overlap: {comparison.BackupRecordsWithoutCurrentOverlap:N0}; overlapping backup records: {comparison.BackupRecordsOverlappingCurrent:N0}."
                : $"향후 지원 예정입니다. 현재 데이터와 겹치지 않는 백업 기록 {comparison.BackupRecordsWithoutCurrentOverlap:N0}개, 겹치는 백업 기록 {comparison.BackupRecordsOverlappingCurrent:N0}개.";
        }

        private async void OnDetailedAnalysisButtonClick(object? sender, EventArgs e)
            => await AnalyzeAsync();

        internal async Task ContinueSelectedModeAsync()
        {
            if (IsDisposed || isAnalyzing || isPreparingFrozen || isConfirmingReanalysis || selectedMode == RestoreModeChoice.Cancel) return;
            if (selectedMode == RestoreModeChoice.CurrentImport)
            {
                if (CanSelectImportPreview) await PreviewCurrentImportAsync();
                return;
            }

            var mode = selectedMode;
            var attempt = mode == RestoreModeChoice.FullReplace ? restoreFromBackup : restoreKeepLater;
            if (attempt is not null && await RunChildModeAsync(attempt) != RestoreAttemptOutcome.Finished) return;
            FinishMode(mode);
        }

        private void FinishMode(RestoreModeChoice mode)
        {
            if (IsDisposed) return;
            Choice = mode;
            DialogResult = DialogResult.OK;
        }

        internal async Task AnalyzeAsync()
        {
            if (detailedComparisonLoader is null || isAnalyzing || isPreparingFrozen || isConfirmingReanalysis)
                return;

            if (plan.DetailedComparison is not null)
            {
                isConfirmingReanalysis = true;
                try
                {
                    if (!confirmReanalysis()) return;
                }
                finally { isConfirmingReanalysis = false; }
                if (IsDisposed) return;
            }

            isAnalyzing = true;
            var generation = ++analysisGeneration;
            continueButton.Enabled = false;
            cancelButton.Enabled = false;
            keepLaterPreviewButton.Enabled = false;
            detailedAnalysisButton.Enabled = false;
            frozenPreparationButton.Enabled = false;
            detailedAnalysisButton.Text = isEnglish ? "Analyzing..." : "분석 중...";
            analysisProgressBar.Visible = true;
            analysisProgressBar.Style = ProgressBarStyle.Marquee;
            analysisProgressBar.Value = 0;
            analysisStatusLabel.Text = isEnglish
                ? "Analyzing backup and current records... Large databases may take time. No data is being restored."
                : "백업과 현재 기록을 분석 중입니다... 기록이 많으면 시간이 걸릴 수 있습니다. 복원은 실행하지 않습니다.";
            try
            {
                var progress = new Progress<RestoreAnalysisProgress>(value =>
                {
                    if (!IsDisposed && isAnalyzing && generation == analysisGeneration) ShowAnalysisProgress(value);
                });
                var comparison = await Task.Run(() => detailedComparisonLoader(progress));
                if (IsDisposed) return;
                detailedAnalysisAttempted = true;
                plan = plan with { DetailedComparison = comparison };
                RefreshPlanText();
                analysisStatusLabel.Text = comparison is null
                    ? (isEnglish ? "Analysis unavailable. No data was changed. You can retry."
                        : "분석 결과를 만들지 못했습니다. 데이터는 변경하지 않았습니다. 다시 시도할 수 있습니다.")
                    : comparison.KeepLaterPreview is null
                        ? (isEnglish ? "Overlap analysis completed; keep-later preview unavailable. No data was changed.\nResults reflect the last analysis. Reanalyze to refresh them."
                            : "겹침 분석 완료. 이후 기록 유지 미리보기는 사용할 수 없습니다. 데이터는 변경하지 않았습니다.\n결과는 마지막 분석 당시 기준입니다. 갱신하려면 재분석을 누르세요.")
                        : (isEnglish ? "Analysis completed. Open Keep-later preview. No data was changed.\nResults reflect the last analysis. Reanalyze to refresh them."
                            : "분석 완료. 이후 기록 유지 미리보기에서 결과를 확인하세요. 데이터는 변경하지 않았습니다.\n결과는 마지막 분석 당시 기준입니다. 갱신하려면 재분석을 누르세요.");
            }
            catch
            {
                if (IsDisposed) return;
                detailedAnalysisAttempted = true;
                plan = plan with { DetailedComparison = null };
                RefreshPlanText();
                analysisStatusLabel.Text = isEnglish ? "Analysis failed. No data was changed. You can retry."
                    : "분석 실패. 데이터는 변경하지 않았습니다. 다시 시도할 수 있습니다.";
            }
            finally
            {
                isAnalyzing = false;
                if (!IsDisposed)
                {
                    analysisProgressBar.Visible = false;
                    detailedAnalysisButton.Text = AnalysisButtonText();
                    detailedAnalysisButton.Enabled = true;
                    continueButton.Enabled = selectedMode != RestoreModeChoice.Cancel;
                    cancelButton.Enabled = true;
                    keepLaterPreviewButton.Enabled = plan.DetailedComparison?.KeepLaterPreview is not null;
                    frozenPreparationButton.Enabled = true;
                }
            }
        }

        internal async Task PrepareFrozenAsync()
        {
            if (prepareFrozen is null || isAnalyzing || isPreparingFrozen || isConfirmingReanalysis) return;
            isPreparingFrozen = true;
            continueButton.Enabled = cancelButton.Enabled = detailedAnalysisButton.Enabled = keepLaterPreviewButton.Enabled = frozenPreparationButton.Enabled = false;
            analysisProgressBar.Style = ProgressBarStyle.Marquee;
            analysisProgressBar.Visible = true;
            analysisStatusLabel.Text = isEnglish ? "Capturing and checking a separate snapshot. No restore will be applied."
                : "별도 스냅샷 확보·점검 중입니다. 실제 복원은 적용하지 않습니다.";
            try { await prepareFrozen(this); }
            finally
            {
                isPreparingFrozen = false;
                if (!IsDisposed)
                {
                    analysisProgressBar.Visible = false;
                    // Recording may have advanced; old overlap analysis must not appear fresh.
                    plan = plan with { DetailedComparison = null };
                    detailedAnalysisAttempted = false;
                    RefreshPlanText();
                    detailedAnalysisButton.Text = AnalysisButtonText();
                    detailedAnalysisButton.Enabled = detailedComparisonLoader is not null;
                    continueButton.Enabled = selectedMode != RestoreModeChoice.Cancel;
                    cancelButton.Enabled = frozenPreparationButton.Enabled = true;
                    analysisStatusLabel.Text = isEnglish ? "Snapshot review closed. No restore was applied. Analyze again for current records."
                        : "스냅샷 점검이 닫혔습니다. 복원은 적용하지 않았습니다. 현재 기록은 다시 분석하세요.";
                }
            }
        }

        internal async Task PreviewCurrentImportAsync()
        {
            if (previewCurrentImport is null) return;
            var outcome = await RunChildModeAsync(previewCurrentImport, isEnglish
                ? "Opening import preview. First analysis or refresh may take a while."
                : "가져오기 미리보기를 여는 중입니다. 처음 또는 다시 분석할 때는 시간이 걸릴 수 있습니다.");
            if (allowCurrentImport && outcome == RestoreAttemptOutcome.Finished) FinishMode(RestoreModeChoice.CurrentImport);
        }

        private async Task PreviewCurrentImportForPeriodAsync()
        {
            if (!CanSelectImportPreview || selectedMode != RestoreModeChoice.CurrentImport || previewCurrentImportForPeriod is null) return;
            if (await RunChildModeAsync(previewCurrentImportForPeriod) == RestoreAttemptOutcome.Finished && allowCurrentImport)
                FinishMode(RestoreModeChoice.CurrentImport);
        }

        private async Task<RestoreAttemptOutcome> RunChildModeAsync(Func<Form, Task<RestoreAttemptOutcome>> attempt,
            string? openingStatus = null)
        {
            if (IsDisposed || isAnalyzing || isPreparingFrozen || isConfirmingReanalysis) return RestoreAttemptOutcome.ReturnToModes;
            isPreparingFrozen = true;
            var canContinue = continueButton.Enabled;
            var canChoosePeriod = periodPreviewButton.Enabled;
            var canAnalyze = detailedAnalysisButton.Enabled;
            var canPreview = keepLaterPreviewButton.Enabled;
            var status = analysisStatusLabel.Text;
            continueButton.Enabled = periodPreviewButton.Enabled = cancelButton.Enabled = detailedAnalysisButton.Enabled = keepLaterPreviewButton.Enabled = frozenPreparationButton.Enabled = false;
            var panels = modeButtons.Select(button => button.Parent).OfType<Panel>()
                .Select(panel => (Panel: panel, panel.Enabled)).ToArray();
            foreach (var (panel, _) in panels) panel.Enabled = false;
            if (openingStatus is not null)
            {
                analysisProgressBar.Style = ProgressBarStyle.Marquee;
                analysisProgressBar.Visible = true;
                analysisStatusLabel.Text = openingStatus;
            }
            try { return await attempt(this); }
            finally
            {
                isPreparingFrozen = false;
                if (!IsDisposed)
                {
                    analysisProgressBar.Visible = false;
                    analysisStatusLabel.Text = status;
                    continueButton.Enabled = canContinue;
                    periodPreviewButton.Enabled = canChoosePeriod;
                    detailedAnalysisButton.Enabled = canAnalyze;
                    keepLaterPreviewButton.Enabled = canPreview;
                    cancelButton.Enabled = frozenPreparationButton.Enabled = true;
                    foreach (var (panel, enabled) in panels) panel.Enabled = enabled;
                }
            }
        }

        private string AnalysisButtonText() => plan.DetailedComparison is not null
            ? (isEnglish ? "Reanalyze" : "재분석")
            : detailedAnalysisAttempted
                ? (isEnglish ? "Retry analysis" : "분석 다시 시도")
                : (isEnglish ? "Detailed analysis" : "상세 분석");

        private void ShowAnalysisProgress(RestoreAnalysisProgress progress)
        {
            var stage = progress.Stage switch
            {
                RestoreAnalysisStage.ExtractBackup => isEnglish ? "Extracting backup" : "백업 추출 중",
                RestoreAnalysisStage.SnapshotCurrent => isEnglish ? "Creating current DB snapshot" : "현재 DB 스냅샷 생성 중",
                RestoreAnalysisStage.ReadBackup => isEnglish ? "Reading backup records" : "백업 기록 조회 중",
                RestoreAnalysisStage.ReadCurrent => isEnglish ? "Reading current records" : "현재 기록 조회 중",
                RestoreAnalysisStage.Compare => isEnglish ? "Comparing record intervals" : "기록 구간 비교 중",
                RestoreAnalysisStage.PrepareMapping => isEnglish ? "Checking identity mapping and snapshot hashes" : "앱·분류 연결과 스냅샷 해시 점검 중",
                _ => isEnglish ? "Classifying records by reference time" : "기준 시각별 기록 집계 중"
            };
            var step = (int)progress.Stage + 1;
            var stages = Enum.GetValues<RestoreAnalysisStage>().Length;
            var unitText = "";
            if (progress.Total is > 0)
            {
                var completed = Math.Clamp(progress.Completed, 0, progress.Total.Value);
                analysisProgressBar.Style = ProgressBarStyle.Continuous;
                analysisProgressBar.Maximum = progress.Total.Value;
                analysisProgressBar.Value = completed;
                unitText = isEnglish ? $" | Table passes {completed}/{progress.Total}" : $" | 테이블 처리 {completed}/{progress.Total}";
            }
            else analysisProgressBar.Style = ProgressBarStyle.Marquee;
            analysisStatusLabel.Text = isEnglish
                ? $"Step {step}/{stages}: {stage}{unitText}\nThe bar shows this stage, not overall time remaining. No data is being restored."
                : $"{step}/{stages}단계: {stage}{unitText}\n막대는 현재 단계의 처리량이며 남은 시간 비율이 아닙니다. 복원은 실행하지 않습니다.";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if ((isAnalyzing || isPreparingFrozen) && e.CloseReason is CloseReason.UserClosing or CloseReason.FormOwnerClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }

        private void RefreshPlanText()
        {
            planLabel.Text = BuildPlanText();
            if (keepLaterDescriptionLabel is not null)
                keepLaterDescriptionLabel.Text = BuildKeepLaterRecordsDescription();
            if (importBackupDescriptionLabel is not null)
                importBackupDescriptionLabel.Text = BuildImportBackupRecordsDescription();
        }
    }

    internal enum RestoreModeChoice
    {
        Cancel,
        FullReplace,
        KeepLater,
        CurrentImport
    }

    internal enum RestoreAttemptOutcome { Finished, ReturnToModes }
}
