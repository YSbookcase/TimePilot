using System.Globalization;

namespace TimePilot.WinForms.KYS24
{
    internal static class UiText
    {
        private static readonly UiTextResources Korean = UiTextResources.CreateKorean();
        private static readonly UiTextResources English = UiTextResources.CreateEnglish();
        private static UiTextResources current = Korean;

        public static UiLanguage CurrentLanguage { get; private set; } = UiLanguage.Korean;

        public static string AppName => "ActiveLogbook";

        public static void UseLanguage(UiLanguage language)
        {
            CurrentLanguage = language;
            current = language == UiLanguage.English ? English : Korean;
            var culture = CultureInfo.GetCultureInfo(language == UiLanguage.English ? "en-US" : "ko-KR");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }

        public static class Common
        {
            public static string Yes => current.Common.Yes;
            public static string No => current.Common.No;
            public static string Ok => current.Common.Ok;
            public static string Save => current.Common.Save;
            public static string Cancel => current.Common.Cancel;
            public static string Apply => current.Common.Apply;
        }

        public static class Main
        {
            public static string FileMenu => current.Main.FileMenu;
            public static string DataRestoreWarningFor(UiLanguage language) =>
                (language == UiLanguage.English ? English : Korean).Main.DataRestoreWarning;
            public static string DataRestoreTitleFor(UiLanguage language) =>
                (language == UiLanguage.English ? English : Korean).Main.DataRestoreTitle;
            public static string ExportCsv => current.Main.ExportCsv;
            public static string ExportRawData => current.Main.ExportRawData;
            public static string CreateDataBackup => current.Main.CreateDataBackup;
            public static string RestoreDataBackup => current.Main.RestoreDataBackup;
            public static string Exit => current.Main.Exit;
            public static string SettingsMenu => current.Main.SettingsMenu;
            public static string Preferences => current.Main.Preferences;
            public static string HelpMenu => current.Main.HelpMenu;
            public static string About => current.Main.About;
            public static string SummaryTab => current.Main.SummaryTab;
            public static string DetailTab => current.Main.DetailTab;
            public static string TimelineTab => current.Main.TimelineTab;
            public static string WindowsRuntimeTrack => current.Main.WindowsRuntimeTrack;
            public static string CategorySummaryTrack => current.Main.CategorySummaryTrack;
            public static string ActivityTimelineTrack => current.Main.ActivityTimelineTrack;
            public static string TimelineFullDay => current.Main.TimelineFullDay;
            public static string TimelineCategoryBucket => current.Main.TimelineCategoryBucket;
            public static string TimelineCategoryBucketAll => current.Main.TimelineCategoryBucketAll;
            public static string TimelineCategoryBucketMinutes(int minutes) =>
                current.Main.TimelineCategoryBucketMinutes(minutes);
            public static string TimelineCategoryBucketHours(int hours) =>
                current.Main.TimelineCategoryBucketHours(hours);
            public static string TimelineCategoryRecordedActiveBasis => current.Main.TimelineCategoryRecordedActiveBasis;
            public static string TimelineCategoryDistributed => current.Main.TimelineCategoryDistributed;
            public static string TimelineOverallCategoryLabel(string categoryName, double share, bool isDistributed) =>
                current.Main.TimelineOverallCategoryLabel(categoryName, share, isDistributed);
            public static string TimelinePreviousView => current.Main.TimelinePreviousView;
            public static string TimelinePreviousRange => current.Main.TimelinePreviousRange;
            public static string TimelineNextRange => current.Main.TimelineNextRange;
            public static string TimelineResetView => current.Main.TimelineResetView;
            public static string TimelineZoomOut => current.Main.TimelineZoomOut;
            public static string TimelineZoomIn => current.Main.TimelineZoomIn;
            public static string TimelinePanPrevious => current.Main.TimelinePanPrevious;
            public static string TimelinePanNext => current.Main.TimelinePanNext;
            public static string TimelineHelp => current.Main.TimelineHelp;
            public static string TimelineHelpTitle => current.Main.TimelineHelpTitle;
            public static string TimelineHelpMessage => current.Main.TimelineHelpMessage;
            public static string TimelineViewRange(string value) => current.Main.TimelineViewRange(value);
            public static string ShowInTimeline => current.Main.ShowInTimeline;
            public static string HighlightInTimeline => current.Main.HighlightInTimeline;
            public static string TimelineHighlightHint => current.Main.TimelineHighlightHint;
            public static string SummaryTimelineHighlightHint => current.Main.SummaryTimelineHighlightHint;
            public static string SummaryIdleAnalysis(
                string activeUsage,
                string idleUsage,
                double inputActivityRatio,
                int idleThresholdMinutes) =>
                current.Main.SummaryIdleAnalysis(activeUsage, idleUsage, inputActivityRatio, idleThresholdMinutes);
            public static string SummaryIdleAnalysisTooltip => current.Main.SummaryIdleAnalysisTooltip;
            public static string IdleThresholdAtDetection(string value) => current.Main.IdleThresholdAtDetection(value);
            public static string ClearTimelineHighlight => current.Main.ClearTimelineHighlight;
            public static string TimelineHighlight(string appName) => current.Main.TimelineHighlight(appName);
            public static string TimelineHighlightSummary(
                string activeUsage,
                double usageRatio,
                int switchCount,
                int segmentCount,
                string longestSegment) =>
                current.Main.TimelineHighlightSummary(activeUsage, usageRatio, switchCount, segmentCount, longestSegment);
            public static string TimelineHighlightSummaryTooltip => current.Main.TimelineHighlightSummaryTooltip;
            public static string Period => current.Main.Period;
            public static string Date => current.Main.Date;
            public static string Calendar => current.Main.Calendar;
            public static string Today => current.Main.Today;
            public static string NotChecked => current.Main.NotChecked;
            public static string CurrentTrackingScopeOnly => current.Main.CurrentTrackingScopeOnly;
            public static string DetailRuntimeFilter => current.Main.DetailRuntimeFilter;
            public static string DetailFilterSummaryApps => current.Main.DetailFilterSummaryApps;
            public static string DetailFilterCurrentScope => current.Main.DetailFilterCurrentScope;
            public static string DetailFilterVisibleApps => current.Main.DetailFilterVisibleApps;
            public static string DetailFilterUserProcesses => current.Main.DetailFilterUserProcesses;
            public static string DetailFilterAllRecords => current.Main.DetailFilterAllRecords;
            public static string DetailDescription => current.Main.DetailDescription;
            public static string DetailHelp => current.Main.DetailHelp;
            public static string DetailHelpTitle => current.Main.DetailHelpTitle;
            public static string DetailHelpMessage => current.Main.DetailHelpMessage;
            public static string DetailHelpCurrentSelection(string selection, string description) =>
                current.Main.DetailHelpCurrentSelection(selection, description);
            public static string DetailTrackingDisabledMessage => current.Main.DetailTrackingDisabledMessage;
            public static string DetailTrackingDisabledOpenPreferences => current.Main.DetailTrackingDisabledOpenPreferences;
            public static string DetailFilterSummaryAppsDescription => current.Main.DetailFilterSummaryAppsDescription;
            public static string DetailFilterCurrentScopeDescription => current.Main.DetailFilterCurrentScopeDescription;
            public static string DetailFilterVisibleAppsDescription => current.Main.DetailFilterVisibleAppsDescription;
            public static string DetailFilterUserProcessesDescription => current.Main.DetailFilterUserProcessesDescription;
            public static string DetailFilterAllRecordsDescription => current.Main.DetailFilterAllRecordsDescription;
            public static string RunningOnly => current.Main.RunningOnly;
            public static string App => current.Main.App;
            public static string Category => current.Main.Category;
            public static string Uncategorized => current.Main.Uncategorized;
            public static string Mixed => current.Main.Mixed;
            public static string SetCategory => current.Main.SetCategory;
            public static string CategoryUpdated(string appName, string categoryName) =>
                current.Main.CategoryUpdated(appName, categoryName);
            public static string Start => current.Main.Start;
            public static string End => current.Main.End;
            public static string Duration => current.Main.Duration;
            public static string Status => current.Main.Status;
            public static string Type => current.Main.Type;
            public static string Pid => current.Main.Pid;
            public static string FirstStartedAt => current.Main.FirstStartedAt;
            public static string FirstObservedAt => current.Main.FirstObservedAt;
            public static string LastObservedAt => current.Main.LastObservedAt;
            public static string ActiveUsageTime => current.Main.ActiveUsageTime;
            public static string IdleRecordedTime => current.Main.IdleRecordedTime;
            public static string IdleRecordedTimeTooltip => current.Main.IdleRecordedTimeTooltip;
            public static string ActiveRatio => current.Main.ActiveRatio;
            public static string SwitchCount => current.Main.SwitchCount;
            public static string TotalActiveUsageTime => current.Main.TotalActiveUsageTime;
            public static string TopApp => current.Main.TopApp;
            public static string TopAppTime => current.Main.TopAppTime;
            public static string Runtime => current.Main.Runtime;
            public static string ActualUsageRatio => current.Main.ActualUsageRatio;
            public static string RuntimeSegmentCount => current.Main.RuntimeSegmentCount;
            public static string ObservationBasis => current.Main.ObservationBasis;
            public static string WindowedApp => current.Main.WindowedApp;
            public static string UserProcess => current.Main.UserProcess;
            public static string AllProcesses => current.Main.AllProcesses;
            public static string HasData => current.Main.HasData;
            public static string NoData => current.Main.NoData;
            public static string Active => current.Main.Active;
            public static string Idle => current.Main.Idle;
            public static string Untracked => current.Main.Untracked;
            public static string TimePilotUntracked => current.Main.TimePilotUntracked;
            public static string Running => current.Main.Running;
            public static string Ended => current.Main.Ended;
            public static string OutsideTrackingScope => current.Main.OutsideTrackingScope;
            public static string NoForegroundApp => current.Main.NoForegroundApp;
            public static string ForegroundPrefix => current.Main.ForegroundPrefix;
            public static string PerformancePrefix => current.Main.PerformancePrefix;
            public static string CsvFilter => current.Main.CsvFilter;
            public static string CsvExportTitle => current.Main.CsvExportTitle;
            public static string ZipFilter => current.Main.ZipFilter;
            public static string RawDataExportTitle => current.Main.RawDataExportTitle;
            public static string RawDataExportWarning => current.Main.RawDataExportWarning;
            public static string DataBackupTitle => current.Main.DataBackupTitle;
            public static string DataRestoreTitle => current.Main.DataRestoreTitle;
            public static string DataBackupWarning => current.Main.DataBackupWarning;
            public static string DataRestoreWarning => current.Main.DataRestoreWarning;
            public static string DataRestoreMissingDatabase => current.Main.DataRestoreMissingDatabase;
            public static string DataRestoreInvalidBackup(string detail) =>
                current.Main.DataRestoreInvalidBackup(detail);
            public static string DataBackupReadmeTitle => current.Main.DataBackupReadmeTitle;
            public static string DataBackupReadmeCreatedAt(string createdAt) =>
                current.Main.DataBackupReadmeCreatedAt(createdAt);
            public static string DataBackupReadmePrivacyNotice => current.Main.DataBackupReadmePrivacyNotice;
            public static string DataBackupReadmeFileList => current.Main.DataBackupReadmeFileList;
            public static string RuntimeDiagnostics => current.Main.RuntimeDiagnostics;
            public static string Sponsor => current.Main.Sponsor;
            public static string SponsorAboutMessage => current.Main.SponsorAboutMessage;
            public static string SponsorOpened => current.Main.SponsorOpened;
            public static string SponsorOpenFailed(string message) => current.Main.SponsorOpenFailed(message);
            public static string RuntimeDiagnosticsTitle => current.Main.RuntimeDiagnosticsTitle;
            public static string RuntimeDiagnosticsNoHistory => current.Main.RuntimeDiagnosticsNoHistory;
            public static string RuntimeDiagnosticsLastRun => current.Main.RuntimeDiagnosticsLastRun;
            public static string RuntimeDiagnosticsStartedAt(string value) =>
                current.Main.RuntimeDiagnosticsStartedAt(value);
            public static string RuntimeDiagnosticsEndedAt(string value) =>
                current.Main.RuntimeDiagnosticsEndedAt(value);
            public static string RuntimeDiagnosticsDuration(string value) =>
                current.Main.RuntimeDiagnosticsDuration(value);
            public static string RuntimeDiagnosticsShutdownReason(string value) =>
                current.Main.RuntimeDiagnosticsShutdownReason(value);
            public static string RuntimeDiagnosticsRecentUnexpectedCount(int count, int total) =>
                current.Main.RuntimeDiagnosticsRecentUnexpectedCount(count, total);
            public static string RuntimeDiagnosticsHistory => current.Main.RuntimeDiagnosticsHistory;
            public static string RuntimeDiagnosticsHistoryItem(string startedAt, string endedAt, string reason, string duration) =>
                current.Main.RuntimeDiagnosticsHistoryItem(startedAt, endedAt, reason, duration);
            public static string RuntimeDiagnosticsSystemEvents => current.Main.RuntimeDiagnosticsSystemEvents;
            public static string RuntimeDiagnosticsSystemEventItem(string occurredAt, string eventType, string details) =>
                current.Main.RuntimeDiagnosticsSystemEventItem(occurredAt, eventType, details);
            public static string RuntimeDiagnosticsNote => current.Main.RuntimeDiagnosticsNote;
            public static string ShutdownReasonNormal => current.Main.ShutdownReasonNormal;
            public static string ShutdownReasonUnexpected => current.Main.ShutdownReasonUnexpected;
            public static string ShutdownReasonSystemShutdown => current.Main.ShutdownReasonSystemShutdown;
            public static string ShutdownReasonClearData => current.Main.ShutdownReasonClearData;
            public static string ShutdownReasonRunning => current.Main.ShutdownReasonRunning;
            public static string ShutdownReasonUnknown => current.Main.ShutdownReasonUnknown;
            public static string SystemEventLock => current.Main.SystemEventLock;
            public static string SystemEventUnlock => current.Main.SystemEventUnlock;
            public static string SystemEventLogon => current.Main.SystemEventLogon;
            public static string SystemEventLogoff => current.Main.SystemEventLogoff;
            public static string SystemEventSuspend => current.Main.SystemEventSuspend;
            public static string SystemEventResume => current.Main.SystemEventResume;
            public static string SystemEventTimePilotStart => current.Main.SystemEventTimePilotStart;
            public static string SystemEventTimePilotExit => current.Main.SystemEventTimePilotExit;
            public static string AboutTitle => current.Main.AboutTitle;
            public static string UsageRatioTooltip => current.Main.UsageRatioTooltip;
            public static string RuntimeLastObservedTooltip => current.Main.RuntimeLastObservedTooltip;
            public static string RuntimeDurationTooltip => current.Main.RuntimeDurationTooltip;
            public static string RuntimeActualUsageRatioTooltip => current.Main.RuntimeActualUsageRatioTooltip;
            public static string RuntimeSegmentCountTooltip => current.Main.RuntimeSegmentCountTooltip;
            public static string RuntimeTrackingTypeTooltip => current.Main.RuntimeTrackingTypeTooltip;
            public static string RuntimeStatusTooltip => current.Main.RuntimeStatusTooltip;
            public static string RuntimeSegmentObservationTooltip => current.Main.RuntimeSegmentObservationTooltip;
            public static string RecordedDateCalendarTooltip => current.Main.RecordedDateCalendarTooltip;
            public static string OpenWindow => current.Main.OpenWindow;
            public static string UsageDataCleared => current.Main.UsageDataCleared;
            public static string StartupPromptTitle => current.Main.StartupPromptTitle;
            public static string StartupPromptMessage => current.Main.StartupPromptMessage;
            public static string SafeModeTitle => current.Main.SafeModeTitle;
            public static string SafeModeMessage => current.Main.SafeModeMessage;
            public static string SafeModeBalloonMessage => current.Main.SafeModeBalloonMessage;
            public static string DuplicateInstanceMessage => current.Main.DuplicateInstanceMessage;
            public static string CsvExportCompleted(int count, string? directory) =>
                current.Main.CsvExportCompleted(count, directory);
            public static string CsvExportFailed(string message) => current.Main.CsvExportFailed(message);
            public static string RawDataExportCompleted(string filePath, int count) =>
                current.Main.RawDataExportCompleted(filePath, count);
            public static string RawDataExportFailed(string message) => current.Main.RawDataExportFailed(message);
            public static string DataBackupCompleted(string filePath, int count) =>
                current.Main.DataBackupCompleted(filePath, count);
            public static string DataBackupFailed(string message) => current.Main.DataBackupFailed(message);
            public static string DataRestorePlan(bool hasSettings, int logCount, DateTimeOffset? createdAt) =>
                current.Main.DataRestorePlan(hasSettings, logCount, createdAt);
            public static string DataRestoreCompleted(int count, string safetyBackupPath) =>
                current.Main.DataRestoreCompleted(count, safetyBackupPath);
            public static string DataRestoreCompletedWithoutSafetyBackup(int count) =>
                current.Main.DataRestoreCompletedWithoutSafetyBackup(count);
            public static string DataRestoreFailed(string message) => current.Main.DataRestoreFailed(message);
            public static string DataRestoreAnalyzingBackup => current.Main.DataRestoreAnalyzingBackup;
            public static string DataRestorePreparing => current.Main.DataRestorePreparing;
            public static string DataRestoreCreatingSafetyBackup => current.Main.DataRestoreCreatingSafetyBackup;
            public static string DataRestoreApplyingBackup => current.Main.DataRestoreApplyingBackup;
            public static string DataRestoreRestartingSession => current.Main.DataRestoreRestartingSession;
        }

        public static class Csv
        {
            public static string Date => current.Csv.Date;
            public static string AppName => current.Csv.AppName;
            public static string Category => current.Csv.Category;
            public static string ProcessName => current.Csv.ProcessName;
            public static string ActiveUsageTime => current.Csv.ActiveUsageTime;
            public static string OverallRatio => current.Csv.OverallRatio;
            public static string SwitchCount => current.Csv.SwitchCount;
            public static string FirstStartedAt => current.Csv.FirstStartedAt;
            public static string LastObservedAt => current.Csv.LastObservedAt;
            public static string StartedAt => current.Csv.StartedAt;
            public static string EndedAt => current.Csv.EndedAt;
            public static string StartTime => current.Csv.StartTime;
            public static string EndTime => current.Csv.EndTime;
            public static string Duration => current.Csv.Duration;
            public static string Status => current.Csv.Status;
            public static string Runtime => current.Csv.Runtime;
            public static string Running => current.Csv.Running;
            public static string Ended => current.Csv.Ended;
        }

        public static class RawDataExport
        {
            public static string ReadmeTitle => current.RawDataExport.ReadmeTitle;
            public static string ReadmePrivacyNotice => current.RawDataExport.ReadmePrivacyNotice;
            public static string ReadmeTableList => current.RawDataExport.ReadmeTableList;
        }

        public static class Preferences
        {
            public static string Title => current.Preferences.Title;
            public static string GeneralTab => current.Preferences.GeneralTab;
            public static string DataTab => current.Preferences.DataTab;
            public static string LanguageLabel => current.Preferences.LanguageLabel;
            public static string KoreanWebSearchSuffixLabel => current.Preferences.KoreanWebSearchSuffixLabel;
            public static string RestoreDefault => current.Preferences.RestoreDefault;
            public static string ResetSettings => current.Preferences.ResetSettings;
            public static string ResetSettingsConfirmation => current.Preferences.ResetSettingsConfirmation;
            public static string DevelopmentResetSettingsConfirmation => current.Preferences.DevelopmentResetSettingsConfirmation;
            public static string IdleThresholdLabel => current.Preferences.IdleThresholdLabel;
            public static string MinuteUnit => current.Preferences.MinuteUnit;
            public static string SecondUnit => current.Preferences.SecondUnit;
            public static string Minutes(int minutes) => current.Preferences.Minutes(minutes);
            public static string Seconds(int seconds) => current.Preferences.Seconds(seconds);
            public static string StartWithWindows => current.Preferences.StartWithWindows;
            public static string StartupDisplayMode => current.Preferences.StartupDisplayMode;
            public static string StartupDisplayModeTray => current.Preferences.StartupDisplayModeTray;
            public static string StartupDisplayModeMainWindow => current.Preferences.StartupDisplayModeMainWindow;
            public static string PerformanceDiagnostics => current.Preferences.PerformanceDiagnostics;
            public static string ProcessRuntimeGroup => current.Preferences.ProcessRuntimeGroup;
            public static string ProcessRuntimeTracking => current.Preferences.ProcessRuntimeTracking;
            public static string ProcessRuntimeScope => current.Preferences.ProcessRuntimeScope;
            public static string ProcessRuntimeScopeHelp => current.Preferences.ProcessRuntimeScopeHelp;
            public static string ProcessRuntimeScopeHelpTitle => current.Preferences.ProcessRuntimeScopeHelpTitle;
            public static string ProcessRuntimeScopeHelpMessage => current.Preferences.ProcessRuntimeScopeHelpMessage;
            public static string ProcessRuntimeScopeHelpCurrentSelection(string selection, string description) =>
                current.Preferences.ProcessRuntimeScopeHelpCurrentSelection(selection, description);
            public static string ProcessRuntimeInterval => current.Preferences.ProcessRuntimeInterval;
            public static string ProcessRuntimeWarning => current.Preferences.ProcessRuntimeWarning;
            public static string ProcessRuntimeDangerWarning => current.Preferences.ProcessRuntimeDangerWarning;
            public static string DataManagementGroup => current.Preferences.DataManagementGroup;
            public static string AutomaticBackupGroup => current.Preferences.AutomaticBackupGroup;
            public static string AutomaticBackupEnabled => current.Preferences.AutomaticBackupEnabled;
            public static string AutomaticBackupFolder => current.Preferences.AutomaticBackupFolder;
            public static string ChooseAutomaticBackupFolder => current.Preferences.ChooseAutomaticBackupFolder;
            public static string AutomaticBackupRetention => current.Preferences.AutomaticBackupRetention;
            public static string AutomaticBackupCopies(int count) => current.Preferences.AutomaticBackupCopies(count);
            public static string AutomaticBackupPrivacy => current.Preferences.AutomaticBackupPrivacy;
            public static string AutomaticBackupNeverRun => current.Preferences.AutomaticBackupNeverRun;
            public static string AutomaticBackupMode => CurrentLanguage == UiLanguage.English ? "Run mode" : "실행 방식";
            public static string AutomaticBackupModeAutomatic => CurrentLanguage == UiLanguage.English
                ? "Automatic throughout day" : "시각 제한 없이 자동";
            public static string AutomaticBackupModeScheduled => CurrentLanguage == UiLanguage.English
                ? "Only after a set time" : "지정 시각 이후에만";
            public static string AutomaticBackupLocalTime => CurrentLanguage == UiLanguage.English
                ? "Daily time (local)" : "매일 실행 시각 (현지 시각)";
            public static string AutomaticBackupPolicy => CurrentLanguage == UiLanguage.English
                ? "While the app is open, backs up changed data at most once per day."
                : "앱 실행 중에만 확인하며, 데이터가 바뀌면 하루 최대 한 번 백업합니다.";
            public static string AutomaticBackupHelp => CurrentLanguage == UiLanguage.English
                ? "Automatic backup help" : "자동 백업 도움말";
            public static string AutomaticBackupCheckHelp => CurrentLanguage == UiLanguage.English
                ? "The next check uses the saved settings and may not create a ZIP. The retention count applies only to automatic backup ZIPs."
                : "다음 확인 시각은 저장된 설정 기준이며, 확인할 때마다 ZIP이 만들어지는 것은 아닙니다. 보관 개수는 자동 백업 ZIP에만 적용됩니다.";
            public static string AutomaticBackupModesHelp => CurrentLanguage == UiLanguage.English
                ? "Automatic throughout day: no time input needed. The app checks at startup and periodically while running.\nOnly after a set time: the app waits until that time each day. If it was closed then, it checks when you open it later that day."
                : "시각 제한 없이 자동: 시각을 입력하지 않아도 백업합니다. 앱 시작 시와 실행 중 주기적으로 확인합니다.\n지정 시각 이후에만: 매일 설정한 시각까지 기다립니다. 그때 앱이 꺼져 있었다면 같은 날 다시 열 때 확인합니다.";
            public static string AutomaticBackupHistory => CurrentLanguage == UiLanguage.English
                ? "Automatic backup history" : "자동 백업 결과";
            public static string AutomaticBackupChecking => CurrentLanguage == UiLanguage.English
                ? "Checking automatic backup..." : "자동 백업 확인 중...";
            public static string AutomaticBackupNoSchedule => CurrentLanguage == UiLanguage.English
                ? "Next check: not scheduled" : "다음 확인: 예정 없음";
            public static string AutomaticBackupNextCheckPending => CurrentLanguage == UiLanguage.English
                ? "Next check: pending" : "다음 확인: 대기 중";
            public static string AutomaticBackupNextCheck(DateTimeOffset at) => CurrentLanguage == UiLanguage.English
                ? $"Next check: {at.ToLocalTime():yyyy-MM-dd HH:mm}"
                : $"다음 확인 예정: {at.ToLocalTime():yyyy-MM-dd HH:mm}";
            public static string AutomaticBackupLastSuccess(DateTimeOffset at) =>
                current.Preferences.AutomaticBackupLastSuccess(at);
            public static string AutomaticBackupLastFailure(DateTimeOffset at) =>
                current.Preferences.AutomaticBackupLastFailure(at);
            public static string AutomaticBackupFolderRequired => current.Preferences.AutomaticBackupFolderRequired;
            public static string AutomaticBackupFolderMustBeExternal =>
                current.Preferences.AutomaticBackupFolderMustBeExternal;
            public static string AutomaticBackupFolderDialogDescription =>
                current.Preferences.AutomaticBackupFolderDialogDescription;
            public static string DataManagementDescription => current.Preferences.DataManagementDescription;
            public static string OpenDataFolder => current.Preferences.OpenDataFolder;
            public static string InstallationInfo => current.Preferences.InstallationInfo;
            public static string InstallationInfoTitle => current.Preferences.InstallationInfoTitle;
            public static string CopyInstallationInfo => current.Preferences.CopyInstallationInfo;
            public static string InstallationInfoCopyFailed(string message) =>
                current.Preferences.InstallationInfoCopyFailed(message);
            public static string ClearUsageData => current.Preferences.ClearUsageData;
            public static string ClearUsageDataPending => current.Preferences.ClearUsageDataPending;
            public static string DataFolderOpenTitle => current.Preferences.DataFolderOpenTitle;
            public static string ClearUsageDataTitle => current.Preferences.ClearUsageDataTitle;
            public static string ClearUsageDataMessage => current.Preferences.ClearUsageDataMessage;
            public static string SponsorLink => current.Preferences.SponsorLink;
            public static string AdvancedTrackingTitle => current.Preferences.AdvancedTrackingTitle;
            public static string WindowedAppsScope => current.Preferences.WindowedAppsScope;
            public static string WindowedAppsScopeDescription => current.Preferences.WindowedAppsScopeDescription;
            public static string UserProcessesScope => current.Preferences.UserProcessesScope;
            public static string UserProcessesScopeDescription => current.Preferences.UserProcessesScopeDescription;
            public static string AllProcessesScope => current.Preferences.AllProcessesScope;
            public static string AllProcessesScopeDescription => current.Preferences.AllProcessesScopeDescription;
            public static string Custom => current.Preferences.Custom;
            public static string AllProcessesRiskMessage => current.Preferences.AllProcessesRiskMessage;
            public static string UserProcessesRiskMessage => current.Preferences.UserProcessesRiskMessage;
            public static string AnyScopeRiskMessage => current.Preferences.AnyScopeRiskMessage;

            public static string DataFolderOpenFailed(string message)
            {
                return current.Preferences.DataFolderOpenFailed(message);
            }

            public static string BackupFolderOpenFailed(string message) =>
                current.Preferences.BackupFolderOpenFailed(message);

            public static string SponsorOpenFailed(string message)
            {
                return current.Preferences.SponsorOpenFailed(message);
            }
        }

        public static class DateStatus
        {
            public static string HasData => current.DateStatus.HasData;
            public static string NoData => current.DateStatus.NoData;
            public static string NotChecked => current.DateStatus.NotChecked;
        }

        public static class CalendarPicker
        {
            public static string MonthTitle(DateTime month) => current.CalendarPicker.MonthTitle(month);
            public static string MonthName(int month) => current.CalendarPicker.MonthName(month);
            public static IReadOnlyList<string> DayNames => current.CalendarPicker.DayNames;
        }

        public static class SummaryPeriod
        {
            public static string SpecificDate => current.SummaryPeriod.SpecificDate;
            public static string CustomRange => current.SummaryPeriod.CustomRange;
            public static string CustomRangeTitle => current.SummaryPeriod.CustomRangeTitle;
            public static string CustomRangeButton => current.SummaryPeriod.CustomRangeButton;
            public static string StartDate => current.SummaryPeriod.StartDate;
            public static string EndDate => current.SummaryPeriod.EndDate;
            public static string InvalidCustomRange => current.SummaryPeriod.InvalidCustomRange;
            public static string Today(string date) => current.SummaryPeriod.Today(date);
            public static string Yesterday(string date) => current.SummaryPeriod.Yesterday(date);
            public static string ThisWeek(string weekStart) => current.SummaryPeriod.ThisWeek(weekStart);
            public static string LastWeek(string weekStart, string weekEnd) =>
                current.SummaryPeriod.LastWeek(weekStart, weekEnd);
            public static string ThisMonth() => current.SummaryPeriod.ThisMonth();
            public static string LastMonth(string monthStart, string monthEnd) =>
                current.SummaryPeriod.LastMonth(monthStart, monthEnd);
            public static string ThisYear(int year) => current.SummaryPeriod.ThisYear(year);
            public static string LastYear(int year) => current.SummaryPeriod.LastYear(year);
        }

        public static class Timeline
        {
            public static string InProgress => current.Timeline.InProgress;
        }

        public static class RuntimeCoverage
        {
            public static string NotChecked => current.RuntimeCoverage.NotChecked;
            public static string Tooltip => current.RuntimeCoverage.Tooltip;
            public static string Coverage(double ratio) => current.RuntimeCoverage.Coverage(ratio);
            public static string Recordable(string duration) => current.RuntimeCoverage.Recordable(duration);
            public static string Tracked(string duration) => current.RuntimeCoverage.Tracked(duration);
            public static string Missing(string duration) => current.RuntimeCoverage.Missing(duration);
            public static string LongestMissing(string duration) => current.RuntimeCoverage.LongestMissing(duration);
            public static string SleepExcluded(string duration) => current.RuntimeCoverage.SleepExcluded(duration);
            public static string LockExcluded(string duration) => current.RuntimeCoverage.LockExcluded(duration);
            public static string BootBeforeTimePilot(string duration) =>
                current.RuntimeCoverage.BootBeforeTimePilot(duration);
        }

        private sealed record UiTextResources(
            CommonText Common,
            MainText Main,
            CsvText Csv,
            RawDataExportText RawDataExport,
            PreferencesText Preferences,
            DateStatusText DateStatus,
            CalendarPickerText CalendarPicker,
            SummaryPeriodText SummaryPeriod,
            TimelineText Timeline,
            RuntimeCoverageText RuntimeCoverage)
        {
            public static UiTextResources CreateKorean()
            {
                return new UiTextResources(
                    new CommonText("예", "아니오", "확인", "저장", "취소", "적용"),
                    new MainText(
                        FileMenu: "파일",
                        ExportCsv: "CSV 내보내기...",
                        ExportRawData: "원본 데이터 전체 내보내기...",
                        CreateDataBackup: "백업 만들기...",
                        RestoreDataBackup: "백업으로 복원...",
                        Exit: "종료",
                        SettingsMenu: "설정",
                        Preferences: "환경 설정...",
                        HelpMenu: "도움말",
                        About: "정보",
                        SummaryTab: "요약",
                        DetailTab: "상세",
                        TimelineTab: "타임라인",
                        WindowsRuntimeTrack: "Windows",
                        CategorySummaryTrack: "분류",
                        ActivityTimelineTrack: "활동",
                        TimelineFullDay: "전체 보기",
                        TimelineCategoryBucket: "분류 단위",
                        TimelineCategoryBucketAll: "전체",
                        TimelineCategoryBucketMinutes: minutes => $"{minutes}분",
                        TimelineCategoryBucketHours: hours => $"{hours}시간",
                        TimelineCategoryRecordedActiveBasis: "기록된 활성 사용 시간 기준",
                        TimelineCategoryDistributed: "분산됨",
                        TimelineOverallCategoryLabel: (categoryName, share, isDistributed) =>
                            isDistributed
                                ? $"{categoryName} {share.ToString("P0", CultureInfo.CurrentCulture)} · 분산됨"
                                : $"{categoryName} {share.ToString("P0", CultureInfo.CurrentCulture)}",
                        TimelinePreviousView: "이전 보기",
                        TimelinePreviousRange: "이전 구간",
                        TimelineNextRange: "다음 구간",
                        TimelineResetView: "전체",
                        TimelineZoomOut: "-",
                        TimelineZoomIn: "+",
                        TimelinePanPrevious: "◀",
                        TimelinePanNext: "▶",
                        TimelineHelp: "?",
                        TimelineHelpTitle: "타임라인 도움말",
                        TimelineHelpMessage:
                            "타임라인 그래프 조작\n\n"
                            + "- 드래그: 선택한 시간 범위를 확대합니다.\n"
                            + "- + / -: 현재 보기의 가운데를 기준으로 확대/축소합니다.\n"
                            + "- ◀ / ▶: 확대된 보기에서 좌우로 이동합니다.\n"
                            + "- 스크롤바: 확대된 보기에서 원하는 위치로 이동합니다.\n"
                            + "- Ctrl+휠: 마우스 위치를 기준으로 확대/축소합니다.\n"
                            + "- Shift+휠: 좌우로 이동합니다.\n"
                            + "- ← / →: 좌우로 이동합니다.\n"
                            + "- Esc: 전체 보기로 돌아갑니다.\n\n"
                            + "우클릭 동작\n"
                            + "- 행 우클릭: 앱 전체 강조, 구간 강조, 분류 설정을 할 수 있습니다.\n"
                            + "- 분류 막대 우클릭: 해당 구간의 앱 통계를 볼 수 있습니다.\n"
                            + "- 윈도우 막대 우클릭: 시스템 이벤트 목록을 볼 수 있습니다.\n\n"
                            + "표 형태의 목록에서는 Shift+휠로 좌우 이동할 수 있습니다.",
                        TimelineViewRange: value => $"보기 범위: {value}",
                        ShowInTimeline: "타임라인에서 보기",
                        HighlightInTimeline: "타임라인에서 강조",
                        TimelineHighlightHint: "우클릭: 강조/통계",
                        SummaryTimelineHighlightHint: "앱 행을 우클릭해 타임라인에서 강조할 수 있습니다.",
                        SummaryIdleAnalysis: (activeUsage, idleUsage, inputActivityRatio, idleThresholdMinutes) =>
                            $"입력 활동 요약: 활성 시간 {activeUsage} · 유휴 시간 {idleUsage} · 입력 활동 비율 {inputActivityRatio.ToString("P1", CultureInfo.CurrentCulture)} · 현재 유휴 기준 {idleThresholdMinutes:N0}분",
                        SummaryIdleAnalysisTooltip:
                            "유휴 시간은 설정한 기준 이상 키보드/마우스 입력이 없었던 시간입니다.\n"
                            + "자리 비움뿐 아니라 읽기, 영상 시청, 대기 상태도 포함될 수 있습니다.\n"
                            + "입력 활동 비율은 활성 시간 / (활성 시간 + 유휴 시간)입니다.\n"
                            + "새로 기록되는 유휴 구간에는 당시 유휴 기준이 함께 저장됩니다. 일부 기존 기록은 기준을 알 수 없을 수 있습니다.",
                        IdleThresholdAtDetection: value => $"기록 당시 유휴 기준 {value}",
                        ClearTimelineHighlight: "해제",
                        TimelineHighlight: appName => $"앱 강조: {appName}",
                        TimelineHighlightSummary: (activeUsage, usageRatio, switchCount, segmentCount, longestSegment) =>
                            $"강조 앱 요약: 활성 시간 {activeUsage} · 전체 활성 시간 대비 {usageRatio.ToString("P1", CultureInfo.CurrentCulture)} · 전환 횟수 {switchCount:N0} · 타임라인 구간 {segmentCount:N0} · 최장 연속 사용 {longestSegment}",
                        TimelineHighlightSummaryTooltip:
                            "이 요약은 현재 타임라인에서 강조 중인 앱의 선택 날짜 기준 데이터입니다.\n"
                            + "활성 시간은 유휴 시간을 제외한 foreground 사용 시간입니다.\n"
                            + "전체 활성 시간 대비는 선택 날짜의 전체 활성 사용 시간 중 강조 앱의 활성 사용 시간이 차지하는 비율입니다.\n"
                            + "타임라인 구간과 최장 연속 사용은 타임라인에 표시되는 해당 앱의 활동 구간 기준입니다.\n"
                            + "유휴 시간 분석은 별도 요약 지표로 확장할 예정입니다.",
                        Period: "기간",
                        Date: "날짜",
                        Calendar: "달력",
                        Today: "오늘",
                        NotChecked: "확인 전",
                        CurrentTrackingScopeOnly: "현재 추적 범위만",
                        DetailRuntimeFilter: "표시",
                        DetailFilterSummaryApps: "요약에 표시된 앱",
                        DetailFilterCurrentScope: "현재 추적 범위",
                        DetailFilterVisibleApps: "화면에 보이는 앱",
                        DetailFilterUserProcesses: "사용자 프로세스",
                        DetailFilterAllRecords: "모든 감지 기록",
                        DetailDescription: "상세 탭은 앱이 실행되어 있었던 시간과 구간을 보여줍니다. 요약과 다르게 직접 사용하지 않은 실행 기록도 포함될 수 있습니다.",
                        DetailHelp: "?",
                        DetailHelpTitle: "상세 탭 도움말",
                        DetailHelpCurrentSelection: (selection, description) => $"현재 선택: {selection}\n\n{description}",
                        DetailFilterSummaryAppsDescription: "선택한 날짜의 요약 탭에 표시되는 앱만 보여줍니다. 실제로 foreground에서 사용한 앱을 중심으로 상세 실행 기록을 확인할 때 사용합니다.",
                        DetailFilterCurrentScopeDescription: "현재 백그라운드 앱 추적 설정에 맞는 기록만 보여줍니다. 설정이 바뀌면 과거에 기록된 일부 항목이 제외될 수 있습니다.",
                        DetailFilterVisibleAppsDescription: "창이 감지된 앱입니다. 작업관리자의 앱 항목과 비슷하지만 완전히 동일하지 않을 수 있습니다.",
                        DetailFilterUserProcessesDescription: "현재 로그인한 사용자 세션에서 실행된 프로세스입니다. 창이 없는 백그라운드 앱이나 트레이 앱도 포함될 수 있습니다.",
                        DetailFilterAllRecordsDescription: "과거에 감지되었거나 저장된 모든 실행 기록을 보여줍니다. 현재 설정의 추적 대상이 아닐 수 있습니다.",
                        DetailHelpMessage:
                            "전체 표시 옵션:\n\n" +
                            "요약에 표시된 앱: 선택한 날짜의 요약 탭에 표시되는 앱만 보여줍니다.\n\n" +
                            "현재 추적 범위: 현재 백그라운드 앱 추적 설정에 맞는 기록만 보여줍니다.\n\n" +
                            "화면에 보이는 앱: 창이 감지된 앱입니다. 작업관리자의 앱 항목과 비슷하지만 완전히 동일하지 않을 수 있습니다.\n\n" +
                            "사용자 프로세스: 현재 로그인한 사용자 세션에서 실행된 프로세스입니다. 창이 없어도 포함될 수 있습니다.\n\n" +
                            "모든 감지 기록: 과거에 감지되었거나 저장된 모든 실행 기록을 보여줍니다.\n\n" +
                            "실행 구간 수는 겹치거나 이어진 실행 세션을 병합한 구간 수입니다. 아래 목록은 병합 전 개별 감지 세션을 보여주므로 행 수와 다를 수 있습니다.",
                        DetailTrackingDisabledMessage: "백그라운드 앱 추적이 꺼져 있어 새 실행 기록이 쌓이지 않습니다. 상세 탭은 기존 기록만 표시하며, 요약/타임라인의 현재 사용 앱 기록은 계속 동작할 수 있습니다.",
                        DetailTrackingDisabledOpenPreferences: "환경 설정 열기",
                        RunningOnly: "실행 중만",
                        App: "앱",
                        Category: "분류",
                        Uncategorized: "미분류",
                        Mixed: "혼합",
                        SetCategory: "분류 지정",
                        CategoryUpdated: (appName, categoryName) => $"{appName} 분류를 {categoryName}(으)로 변경했습니다.",
                        Start: "시작",
                        End: "종료",
                        Duration: "시간",
                        Status: "상태",
                        Type: "유형",
                        Pid: "PID",
                        FirstStartedAt: "첫 시작",
                        FirstObservedAt: "첫 감지",
                        LastObservedAt: "마지막 감지",
                        ActiveUsageTime: "활성 사용 시간",
                        IdleRecordedTime: "유휴 기록 시간",
                        IdleRecordedTimeTooltip: "마지막 입력 이후 설정한 유휴 기준 시간이 지난 뒤부터 ActiveLogbook이 유휴로 기록한 시간입니다. 읽기, 영상 시청, 대기, 자리 비움이 포함될 수 있습니다. 유휴 기준에 도달하기 전의 입력 없음 시간은 포함되지 않습니다.",
                        ActiveRatio: "활성 비중",
                        SwitchCount: "전환 횟수",
                        TotalActiveUsageTime: "총 활성 사용 시간",
                        TopApp: "가장 많이 사용한 앱",
                        TopAppTime: "주요 앱 시간",
                        Runtime: "실행 시간",
                        ActualUsageRatio: "실사용 비율",
                        RuntimeSegmentCount: "실행 구간",
                        ObservationBasis: "관측 기준",
                        WindowedApp: "화면 앱",
                        UserProcess: "사용자 프로세스",
                        AllProcesses: "전체 프로세스",
                        HasData: "기록 있음",
                        NoData: "기록 없음",
                        Active: "활성",
                        Idle: "유휴",
                        Untracked: "미실행",
                        TimePilotUntracked: "ActiveLogbook 미실행",
                        Running: "실행 중",
                        Ended: "종료",
                        OutsideTrackingScope: "추적 범위 밖",
                        NoForegroundApp: "(없음)",
                        ForegroundPrefix: "전경: ",
                        PerformancePrefix: "성능: ",
                        CsvFilter: "CSV 파일 (*.csv)|*.csv",
                        CsvExportTitle: "CSV 내보내기",
                        ZipFilter: "ZIP 파일 (*.zip)|*.zip",
                        RawDataExportTitle: "원본 데이터 전체 내보내기",
                        RawDataExportWarning: "외부 분석 도구나 저장 데이터 진단을 위해 전체 기간의 내부 테이블 CSV를 ZIP으로 내보냅니다. 복원용 백업이 아니며, 복원하려면 '백업 만들기'를 사용하세요.\n\n앱 이름, 프로세스 이름, 실행 경로, 사용 시간, 실행 기록이 포함될 수 있습니다. 공유와 외부 보관에 주의하세요. 계속할까요?",
                        DataBackupTitle: "ActiveLogbook 백업",
                        DataRestoreTitle: "백업으로 복원",
                        DataBackupWarning: "백업 파일에는 사용 기록 데이터베이스와 설정이 포함됩니다. 개인 사용 기록이 들어 있으므로 보관과 공유에 주의하세요.\n\n백업을 만들까요?",
                        DataRestoreWarning: "현재 사용 기록을 백업 내용으로 대체하며, 백업 이후 기록은 사라질 수 있습니다. 백업에 설정이 있으면 현재 설정도 대체됩니다.\n복원 전에 안전 백업을 만들 수 있습니다.",
                        DataRestoreMissingDatabase: "백업 파일에 timepilot.db가 없어 복원할 수 없습니다.",
                        DataRestoreInvalidBackup: detail => $"ActiveLogbook 백업 파일이 아니거나 백업 파일이 손상되었습니다.\n\n{detail}",
                        DataBackupReadmeTitle: "ActiveLogbook 백업",
                        DataBackupReadmeCreatedAt: createdAt => $"생성 시각: {createdAt}",
                        DataBackupReadmePrivacyNotice: "이 ZIP 파일에는 ActiveLogbook 사용 기록 데이터베이스와 설정이 포함되어 있습니다. 앱 이름, 프로세스 이름, 실행 경로, 사용 시간, 실행 기록 등 개인 사용 기록이 포함될 수 있으므로 공유와 보관에 주의하세요.",
                        DataBackupReadmeFileList: "포함 파일:",
                        RuntimeDiagnostics: "실행 진단",
                        Sponsor: "후원하기...",
                        SponsorAboutMessage: "ActiveLogbook 개발을 응원하고 싶다면 도움말 > 후원하기에서 GitHub Sponsors 페이지를 열 수 있습니다.",
                        SponsorOpened: "후원 페이지를 열었습니다.",
                        SponsorOpenFailed: message => $"후원 페이지를 열지 못했습니다.\n\n{message}",
                        RuntimeDiagnosticsTitle: "ActiveLogbook 실행 진단",
                        RuntimeDiagnosticsNoHistory: "아직 확인할 수 있는 이전 실행 기록이 없습니다.",
                        RuntimeDiagnosticsLastRun: "최근 종료된 실행",
                        RuntimeDiagnosticsStartedAt: value => $"시작: {value}",
                        RuntimeDiagnosticsEndedAt: value => $"종료: {value}",
                        RuntimeDiagnosticsDuration: value => $"실행 시간: {value}",
                        RuntimeDiagnosticsShutdownReason: value => $"종료 이유: {value}",
                        RuntimeDiagnosticsRecentUnexpectedCount: (count, total) => $"최근 {total}회 중 예상치 못한 종료: {count}회",
                        RuntimeDiagnosticsHistory: "최근 실행 이력",
                        RuntimeDiagnosticsHistoryItem: (startedAt, endedAt, reason, duration) => $"- {startedAt} ~ {endedAt} · {reason} · {duration}",
                        RuntimeDiagnosticsSystemEvents: "최근 Windows 이벤트",
                        RuntimeDiagnosticsSystemEventItem: (occurredAt, eventType, details) => $"- {occurredAt} · {eventType} · {details}",
                        RuntimeDiagnosticsNote: "Windows 종료/다시 시작으로 인한 종료는 비정상 종료가 아닙니다. 예상치 못한 종료가 반복되면 안전모드나 성능 문제 진단과 함께 확인하세요.",
                        ShutdownReasonNormal: "정상 종료",
                        ShutdownReasonUnexpected: "예상치 못한 종료",
                        ShutdownReasonSystemShutdown: "Windows 종료 또는 다시 시작",
                        ShutdownReasonClearData: "사용 기록 삭제 중 재시작",
                        ShutdownReasonRunning: "실행 중",
                        ShutdownReasonUnknown: "알 수 없음",
                        SystemEventLock: "잠금",
                        SystemEventUnlock: "잠금 해제",
                        SystemEventLogon: "로그온",
                        SystemEventLogoff: "로그오프",
                        SystemEventSuspend: "절전",
                        SystemEventResume: "복귀",
                        SystemEventTimePilotStart: "ActiveLogbook 시작",
                        SystemEventTimePilotExit: "ActiveLogbook 종료",
                        AboutTitle: "ActiveLogbook 정보",
                        UsageRatioTooltip: "선택 기간 전체 활성 사용 시간 중 이 앱이 차지한 비율입니다.",
                        RuntimeLastObservedTooltip: "백그라운드 앱 추적이 실제로 마지막 관측한 시각입니다.",
                        RuntimeDurationTooltip: "실행 중인 앱은 현재 시각 기준으로 계속 증가하고, 종료된 앱은 마지막 관측 시각까지 계산합니다.",
                        RuntimeActualUsageRatioTooltip: "실행 시간 중 실제 foreground 활성 사용 시간이 차지한 비율입니다.",
                        RuntimeSegmentCountTooltip: "겹치거나 이어진 실행 세션을 병합한 구간 수입니다. 아래 목록은 병합 전 개별 감지 세션을 보여주므로 행 수와 다를 수 있습니다.",
                        RuntimeTrackingTypeTooltip: "화면 앱은 창이 감지된 앱입니다. 작업관리자의 앱 항목과 비슷하지만 완전히 동일하지 않을 수 있습니다.",
                        RuntimeStatusTooltip: "현재 설정 기준으로 실행 중, 종료, 추적 범위 밖 상태를 표시합니다.",
                        RuntimeSegmentObservationTooltip: "해당 개별 감지 세션이 어떤 기준으로 관측되었는지 표시합니다. 같은 앱 안에서도 화면 앱과 사용자 프로세스가 섞일 수 있습니다.",
                        RecordedDateCalendarTooltip: "기록이 있는 날짜는 달력에서 굵게 표시됩니다.",
                        OpenWindow: "창 열기",
                        UsageDataCleared: "사용 기록을 삭제했습니다.",
                        StartupPromptTitle: "ActiveLogbook 자동 시작",
                        StartupPromptMessage: "Windows 시작 시 ActiveLogbook을 자동으로 실행할까요?\n\n나중에 환경 설정에서 언제든 변경할 수 있습니다.",
                        SafeModeTitle: "ActiveLogbook 안전모드",
                        SafeModeMessage: "이전 실행에서 위험한 백그라운드 앱 추적 설정으로 짧은 시간 안에 비정상 종료가 반복된 것으로 보입니다.\n\n안전모드로 백그라운드 앱 추적만 자동으로 껐습니다. 현재 사용 중인 앱 기록과 유휴 감지는 계속 동작합니다.\n\n다시 사용하려면 설정 > 환경 설정에서 백그라운드 앱 추적을 켜주세요.",
                        SafeModeBalloonMessage: "반복 비정상 종료를 피하기 위해 백그라운드 앱 추적을 자동으로 껐습니다.",
                        DuplicateInstanceMessage: "ActiveLogbook이 이미 실행 중입니다. 트레이 아이콘을 확인해 주세요.",
                        CsvExportCompleted: (count, directory) => $"CSV 파일 {count}개를 내보냈습니다.\n\n{directory}",
                        CsvExportFailed: message => $"CSV 내보내기에 실패했습니다.\n\n{message}",
                        RawDataExportCompleted: (filePath, count) => $"원본 데이터 파일 {count}개를 내보냈습니다.\n\n{filePath}",
                        RawDataExportFailed: message => $"원본 데이터 내보내기에 실패했습니다.\n\n{message}",
                        DataBackupCompleted: (filePath, count) => $"백업 파일을 만들었습니다. 포함 파일 {count}개\n\n{filePath}",
                        DataBackupFailed: message => $"백업 만들기에 실패했습니다.\n\n{message}",
                        DataRestorePlan: (hasSettings, logCount, createdAt) =>
                            $"이 백업에는 사용 기록 데이터베이스{(hasSettings ? ", 설정" : "")}{(logCount > 0 ? $", 로그 {logCount}개" : "")}가 포함되어 있습니다."
                            + (createdAt is { } value ? $"\n백업 생성 시각: {value.ToLocalTime():yyyy-MM-dd HH:mm:ss}" : ""),
                        DataRestoreCompleted: (count, safetyBackupPath) => $"백업에서 복원했습니다. 복원 파일 {count}개\n\n복원 전 안전 백업:\n{safetyBackupPath}\n\n복원 직전 상태로 돌아가려면 이 안전 백업으로 복원하세요.",
                        DataRestoreCompletedWithoutSafetyBackup: count => $"백업에서 복원했습니다. 복원 파일 {count}개\n\n사용자 선택에 따라 안전 백업은 생성되지 않았습니다. 복원 직전 상태로 되돌릴 안전 백업 파일은 없습니다.",
                        DataRestoreFailed: message => $"백업에서 복원하지 못했습니다.\n\n{message}",
                        DataRestoreAnalyzingBackup: "백업 파일을 확인하고 있습니다…",
                        DataRestorePreparing: "백업 복원 준비 중...",
                        DataRestoreCreatingSafetyBackup: "복원 전 안전 백업 생성 중...",
                        DataRestoreApplyingBackup: "백업 데이터 적용 중...",
                        DataRestoreRestartingSession: "ActiveLogbook 기록 세션 다시 시작 중..."),
                    new CsvText(
                        Date: "날짜",
                        AppName: "앱 이름",
                        Category: "분류",
                        ProcessName: "프로세스 이름",
                        ActiveUsageTime: "활성 사용 시간",
                        OverallRatio: "전체 대비 비율",
                        SwitchCount: "전환 횟수",
                        FirstStartedAt: "첫 시작",
                        LastObservedAt: "마지막 감지",
                        StartedAt: "시작 일시",
                        EndedAt: "종료 일시",
                        StartTime: "시작 시간",
                        EndTime: "종료 시간",
                        Duration: "지속 시간",
                        Status: "상태",
                        Runtime: "실행 시간",
                        Running: "실행 중",
                        Ended: "종료"),
                    new RawDataExportText(
                        ReadmeTitle: "ActiveLogbook 원본 데이터 내보내기",
                        ReadmePrivacyNotice: "이 ZIP 파일에는 기간 제한 없이 내보낸 전체 원본 데이터가 포함되어 있습니다. ActiveLogbook 내부 SQLite 테이블에 가까운 형태이며, 앱 이름, 프로세스 이름, 실행 파일 경로, 사용 시간, 실행 구간 등 개인 사용 기록이 포함될 수 있으므로 공유와 보관에 주의하세요.",
                        ReadmeTableList: "포함된 CSV 파일과 컬럼:"),
                    new PreferencesText(
                        Title: "환경 설정",
                        GeneralTab: "일반",
                        DataTab: "데이터 및 백업",
                        LanguageLabel: "표시 언어",
                        KoreanWebSearchSuffixLabel: "한국어 검색 접미사",
                        RestoreDefault: "기본값",
                        ResetSettings: "설정 초기화...",
                        DevelopmentResetSettingsConfirmation: "이 창의 동작 옵션을 기본값으로 되돌릴까요? 자동백업 사용은 꺼집니다.\n\n개발 데이터 실행에서는 Windows 자동실행 설정을 변경하지 않습니다. 표시 언어, 백업 폴더와 백업 이력은 유지합니다. 사용 기록, 앱 분류, 백업 파일, 화면 배치는 변경하지 않습니다. 예약된 기록 삭제도 취소합니다.\n\n저장을 눌러야 적용됩니다. 취소하면 기존 설정을 유지합니다.",
                        ResetSettingsConfirmation: "이 창의 동작 옵션을 기본값으로 되돌릴까요? Windows 자동실행은 켜지고 자동백업 사용은 꺼집니다.\n\n표시 언어, 백업 폴더와 백업 이력은 유지합니다. 사용 기록, 앱 분류, 백업 파일, 화면 배치는 삭제하거나 변경하지 않습니다. 예약된 기록 삭제도 취소합니다.\n\n저장을 눌러야 적용됩니다. 취소하면 기존 설정을 유지합니다.",
                        IdleThresholdLabel: "유휴 판단 대기시간",
                        MinuteUnit: "분",
                        SecondUnit: "초",
                        Minutes: minutes => $"{minutes}분",
                        Seconds: seconds => $"{seconds}초",
                        StartWithWindows: "Windows 시작 시 자동 실행",
                        StartupDisplayMode: "자동 시작 화면",
                        StartupDisplayModeTray: "트레이에서 시작",
                        StartupDisplayModeMainWindow: "기본 창 열기",
                        PerformanceDiagnostics: "성능 진단 표시",
                        ProcessRuntimeGroup: "백그라운드 앱 추적",
                        ProcessRuntimeTracking: "실행 중 앱 세션 추적",
                        ProcessRuntimeScope: "추적 범위",
                        ProcessRuntimeScopeHelp: "?",
                        ProcessRuntimeScopeHelpTitle: "백그라운드 앱 추적 범위 도움말",
                        ProcessRuntimeScopeHelpCurrentSelection: (selection, description) => $"현재 선택: {selection}\n\n{description}",
                        ProcessRuntimeScopeHelpMessage:
                            "전체 추적 범위:\n\n" +
                            "화면에 보이는 앱만: 창이 감지된 앱을 추적합니다. 작업관리자의 앱 항목과 비슷하지만 완전히 동일하지 않을 수 있습니다.\n\n" +
                            "모든 사용자 프로세스: 현재 로그인한 사용자 세션에서 실행 중인 프로세스를 추적합니다. 창이 없는 백그라운드 앱이나 트레이 앱도 포함될 수 있습니다.\n\n" +
                            "모든 프로세스: ActiveLogbook이 접근 가능한 실행 중 프로세스 전체를 추적합니다. 시스템/서비스 프로세스가 일부 포함될 수 있고 성능 부담과 저장 데이터가 늘어날 수 있습니다.\n\n" +
                            "확인 주기를 짧게 하거나 추적 범위를 넓히면 CPU 사용량, 배터리 소모, 저장 데이터가 증가할 수 있습니다. 반복 비정상 종료가 감지되면 안전모드가 백그라운드 앱 추적을 자동으로 끌 수 있습니다.",
                        ProcessRuntimeInterval: "확인 주기",
                        ProcessRuntimeWarning: "짧은 확인 주기는 CPU 사용량, 배터리 소모, 저장 데이터 증가를 유발할 수 있습니다.",
                        ProcessRuntimeDangerWarning: "위험 설정입니다. 반복 비정상 종료가 감지되면 다음 실행에서 백그라운드 앱 추적이 자동으로 꺼질 수 있습니다.",
                        DataManagementGroup: "데이터 관리",
                        AutomaticBackupGroup: "외부 자동 백업",
                        AutomaticBackupEnabled: "자동 백업 사용",
                        AutomaticBackupFolder: "백업 폴더",
                        ChooseAutomaticBackupFolder: "찾아보기...",
                        AutomaticBackupRetention: "보관 개수",
                        AutomaticBackupCopies: count => $"{count}개",
                        AutomaticBackupPrivacy: "선택한 외부 폴더에 개인 사용 기록이 포함된 ZIP 파일이 저장됩니다.",
                        AutomaticBackupNeverRun: "아직 자동 백업을 만들지 않았습니다.",
                        AutomaticBackupLastSuccess: at => $"최근 성공: {at.ToLocalTime():yyyy-MM-dd HH:mm}",
                        AutomaticBackupLastFailure: at => $"최근 실패: {at.ToLocalTime():yyyy-MM-dd HH:mm}",
                        AutomaticBackupFolderRequired: "자동 백업을 사용하려면 백업 폴더를 선택하세요.",
                        AutomaticBackupFolderMustBeExternal: "자동 백업 폴더는 앱 데이터 폴더 밖에 있어야 합니다.",
                        AutomaticBackupFolderDialogDescription: "ActiveLogbook 자동 백업을 저장할 외부 폴더를 선택하세요.",
                        DataManagementDescription: "기록과 설정 저장 위치를 관리합니다.",
                        OpenDataFolder: "폴더 열기",
                        InstallationInfo: "설치 및 데이터 정보",
                        InstallationInfoTitle: "설치 및 데이터 정보",
                        CopyInstallationInfo: "복사",
                        InstallationInfoCopyFailed: message => $"정보를 복사하지 못했습니다.\n\n{message}",
                        ClearUsageData: "기록 삭제",
                        ClearUsageDataPending: "삭제 예정",
                        DataFolderOpenTitle: "데이터 폴더 열기",
                        ClearUsageDataTitle: "사용 기록 삭제",
                        ClearUsageDataMessage: "저장을 누르면 앱 사용 기록과 타임라인 기록이 삭제됩니다.\n\n환경 설정과 Windows 시작 시 자동 실행 설정은 유지됩니다.",
                        SponsorLink: "ActiveLogbook 개발 후원",
                        AdvancedTrackingTitle: "고급 추적 설정",
                        WindowedAppsScope: "화면에 보이는 앱만",
                        WindowedAppsScopeDescription: "창이 감지된 앱을 추적합니다. 작업관리자의 앱 항목과 비슷하지만 완전히 동일하지 않을 수 있습니다.",
                        UserProcessesScope: "모든 사용자 프로세스",
                        UserProcessesScopeDescription: "현재 로그인한 사용자 세션에서 실행 중인 프로세스를 추적합니다. 창이 없는 백그라운드 앱이나 트레이 앱도 포함될 수 있습니다.",
                        AllProcessesScope: "모든 프로세스",
                        AllProcessesScopeDescription: "ActiveLogbook이 접근 가능한 실행 중 프로세스 전체를 추적합니다. 시스템/서비스 프로세스가 일부 포함될 수 있고 성능 부담과 저장 데이터가 늘어날 수 있습니다.",
                        Custom: "사용자 지정",
                        AllProcessesRiskMessage: "모든 프로세스를 10초 미만 주기로 추적하면 환경에 따라 ActiveLogbook이 멈추거나 비정상 종료될 수 있습니다.\n\n같은 설정으로 짧은 실행 후 비정상 종료가 반복되면 다음 실행에서 백그라운드 앱 추적이 자동으로 꺼집니다.\n\n이 위험 설정을 저장하시겠습니까?",
                        UserProcessesRiskMessage: "모든 사용자 프로세스를 5초 이하 주기로 추적하면 CPU 사용량과 저장 데이터가 크게 증가할 수 있습니다.\n\n같은 설정으로 짧은 실행 후 비정상 종료가 반복되면 다음 실행에서 백그라운드 앱 추적이 자동으로 꺼집니다.\n\n이 위험 설정을 저장하시겠습니까?",
                        AnyScopeRiskMessage: "3초 이하 확인 주기는 추적 범위와 관계없이 시스템 부하와 저장 데이터 증가를 유발할 수 있습니다.\n\n같은 설정으로 짧은 실행 후 비정상 종료가 반복되면 다음 실행에서 백그라운드 앱 추적이 자동으로 꺼집니다.\n\n이 위험 설정을 저장하시겠습니까?",
                        DataFolderOpenFailed: message => $"데이터 폴더를 열 수 없습니다.\n\n{message}",
                        BackupFolderOpenFailed: message => $"백업 폴더를 열 수 없습니다.\n\n{message}",
                        SponsorOpenFailed: message => $"후원 페이지를 열 수 없습니다.\n\n{message}"),
                    new DateStatusText("기록 있음", "기록 없음", "확인 전"),
                    new CalendarPickerText(
                        MonthTitle: month => string.Format(CultureInfo.CurrentCulture, "{0:yyyy}년 {0:M월}", month),
                        MonthName: month => $"{month}월",
                        DayNames: ["일", "월", "화", "수", "목", "금", "토"]),
                    new SummaryPeriodText(
                        SpecificDate: "특정 날짜",
                        CustomRange: "사용자 지정 기간",
                        CustomRangeTitle: "요약 기간 설정",
                        CustomRangeButton: "기간 설정",
                        StartDate: "시작일",
                        EndDate: "종료일",
                        InvalidCustomRange: "종료일은 시작일 이후여야 합니다.",
                        Today: date => $"오늘 ({date})",
                        Yesterday: date => $"어제 ({date})",
                        ThisWeek: weekStart => $"이번 주({weekStart}~오늘)",
                        LastWeek: (weekStart, weekEnd) => $"지난 주({weekStart}~{weekEnd})",
                        ThisMonth: () => "이번 달(1일~오늘)",
                        LastMonth: (monthStart, monthEnd) => $"지난 달({monthStart}~{monthEnd})",
                        ThisYear: year => $"올해({year}.01~오늘)",
                        LastYear: year => $"작년({year})"),
                    new TimelineText("진행 중"),
                    new RuntimeCoverageText(
                        NotChecked: "기록 상태 -",
                        Tooltip: "기록 상태는 선택 기간에서 ActiveLogbook이 기록 가능했던 시간 중 실제 기록을 남긴 비율입니다.\n\n기록 가능 시간은 Windows 실행 추정 시간에서 절전 및 잠금 구간을 제외해 계산합니다. 잠금 중에는 LockApp 같은 시스템 화면이 기록될 수 있지만, 사용자가 일반 앱을 조작할 수 있는 상태로 보지 않습니다.\n\n이 값은 활성/유휴 시간, 집중도, 생산성 점수가 아닙니다. Windows 실행/절전/잠금 구간은 이벤트 또는 추정 기반이므로 실제 상태와 차이가 있을 수 있습니다.",
                        Coverage: ratio => string.Format(CultureInfo.CurrentCulture, "기록 상태 {0:P1}", ratio),
                        Recordable: duration => $"기록 대상 {duration}",
                        Tracked: duration => $"기록됨 {duration}",
                        Missing: duration => $"미기록 {duration}",
                        LongestMissing: duration => $"최장 미기록 {duration}",
                        SleepExcluded: duration => $"절전 제외 {duration}",
                        LockExcluded: duration => $"잠금 제외 {duration}",
                        BootBeforeTimePilot: duration => $"부팅 후 미실행 {duration}"));
            }

            public static UiTextResources CreateEnglish()
            {
                return new UiTextResources(
                    new CommonText("Yes", "No", "OK", "Save", "Cancel", "Apply"),
                    new MainText(
                        FileMenu: "File",
                        ExportCsv: "Export CSV...",
                        ExportRawData: "Export all raw data...",
                        CreateDataBackup: "Create backup...",
                        RestoreDataBackup: "Restore from backup...",
                        Exit: "Exit",
                        SettingsMenu: "Settings",
                        Preferences: "Preferences...",
                        HelpMenu: "Help",
                        About: "About",
                        SummaryTab: "Summary",
                        DetailTab: "Details",
                        TimelineTab: "Timeline",
                        WindowsRuntimeTrack: "Windows",
                        CategorySummaryTrack: "Category",
                        ActivityTimelineTrack: "Activity",
                        TimelineFullDay: "Full day",
                        TimelineCategoryBucket: "Category unit",
                        TimelineCategoryBucketAll: "All",
                        TimelineCategoryBucketMinutes: minutes => $"{minutes} min",
                        TimelineCategoryBucketHours: hours => hours == 1 ? "1 hour" : $"{hours} hours",
                        TimelineCategoryRecordedActiveBasis: "Recorded active time basis",
                        TimelineCategoryDistributed: "distributed",
                        TimelineOverallCategoryLabel: (categoryName, share, isDistributed) =>
                            isDistributed
                                ? $"{categoryName} {share.ToString("P0", CultureInfo.CurrentCulture)} · distributed"
                                : $"{categoryName} {share.ToString("P0", CultureInfo.CurrentCulture)}",
                        TimelinePreviousView: "Previous view",
                        TimelinePreviousRange: "Previous range",
                        TimelineNextRange: "Next range",
                        TimelineResetView: "Full",
                        TimelineZoomOut: "-",
                        TimelineZoomIn: "+",
                        TimelinePanPrevious: "◀",
                        TimelinePanNext: "▶",
                        TimelineHelp: "?",
                        TimelineHelpTitle: "Timeline Help",
                        TimelineHelpMessage:
                            "Timeline chart controls\n\n"
                            + "- Drag: zoom into the selected time range.\n"
                            + "- + / -: zoom around the center of the current view.\n"
                            + "- Left / Right buttons: pan within the zoomed view.\n"
                            + "- Scrollbar: move through the zoomed view.\n"
                            + "- Ctrl+wheel: zoom around the pointer.\n"
                            + "- Shift+wheel: pan left/right.\n"
                            + "- Left / Right keys: pan left/right.\n"
                            + "- Esc: return to the full day.\n\n"
                            + "Right-click actions\n"
                            + "- Row right-click: highlight an app, highlight a segment, or set a category.\n"
                            + "- Category bar right-click: view app stats for that segment.\n"
                            + "- Windows bar right-click: view system events.\n\n"
                            + "In table lists, Shift+wheel scrolls left/right.",
                        TimelineViewRange: value => $"View range: {value}",
                        ShowInTimeline: "Show in timeline",
                        HighlightInTimeline: "Highlight in timeline",
                        TimelineHighlightHint: "Right-click: highlight/stats",
                        SummaryTimelineHighlightHint: "Right-click an app row to highlight it in the timeline.",
                        SummaryIdleAnalysis: (activeUsage, idleUsage, inputActivityRatio, idleThresholdMinutes) =>
                            $"Input activity summary: active time {activeUsage} · idle time {idleUsage} · input activity ratio {inputActivityRatio.ToString("P1", CultureInfo.CurrentCulture)} · current idle threshold {idleThresholdMinutes:N0} min",
                        SummaryIdleAnalysisTooltip:
                            "Idle time is time with no keyboard or mouse input for at least the configured threshold.\n"
                            + "It can include being away, reading, watching video, waiting, or thinking.\n"
                            + "Input activity ratio is active time / (active time + idle time).\n"
                            + "New idle sessions store the idle threshold that was active at the time. Some older records may not have this value.",
                        IdleThresholdAtDetection: value => $"Idle threshold at detection {value}",
                        ClearTimelineHighlight: "Clear",
                        TimelineHighlight: appName => $"App highlight: {appName}",
                        TimelineHighlightSummary: (activeUsage, usageRatio, switchCount, segmentCount, longestSegment) =>
                            $"Highlighted app summary: active time {activeUsage} · share of total active time {usageRatio.ToString("P1", CultureInfo.CurrentCulture)} · switches {switchCount:N0} · timeline segments {segmentCount:N0} · longest continuous use {longestSegment}",
                        TimelineHighlightSummaryTooltip:
                            "This summary is based on the selected date for the app currently highlighted in the timeline.\n"
                            + "Active time is foreground usage time excluding idle time.\n"
                            + "Share of total active time means the highlighted app's active time divided by the selected date's total active usage time.\n"
                            + "Timeline segments and longest continuous use are based on the activity segments shown in the timeline.\n"
                            + "Idle-time analysis will be added as a separate summary metric later.",
                        Period: "Period",
                        Date: "Date",
                        Calendar: "Calendar",
                        Today: "Today",
                        NotChecked: "Not checked",
                        CurrentTrackingScopeOnly: "Current scope only",
                        DetailRuntimeFilter: "Show",
                        DetailFilterSummaryApps: "Apps in summary",
                        DetailFilterCurrentScope: "Current tracking scope",
                        DetailFilterVisibleApps: "Visible apps",
                        DetailFilterUserProcesses: "User processes",
                        DetailFilterAllRecords: "All detected records",
                        DetailDescription: "Details show when apps were running and their runtime segments. Unlike Summary, it can include records that were not directly used in the foreground.",
                        DetailHelp: "?",
                        DetailHelpTitle: "Details Help",
                        DetailHelpCurrentSelection: (selection, description) => $"Current selection: {selection}\n\n{description}",
                        DetailFilterSummaryAppsDescription: "Shows only apps that appear in Summary for the selected date. Use this to inspect runtime records for apps you actually used in the foreground.",
                        DetailFilterCurrentScopeDescription: "Shows records that match the current background app tracking setting. Some past records can be excluded if the setting has changed.",
                        DetailFilterVisibleAppsDescription: "Apps with a detected app window. This is similar to Task Manager's Apps group, but may not match it exactly.",
                        DetailFilterUserProcessesDescription: "Processes running in the current signed-in user session. Background or tray apps without windows can be included.",
                        DetailFilterAllRecordsDescription: "Shows all runtime records that were detected or stored in the past. Some records may be outside the current tracking setting.",
                        DetailHelpMessage:
                            "All display options:\n\n" +
                            "Apps in summary: Shows only apps that appear in Summary for the selected date.\n\n" +
                            "Current tracking scope: Shows records that match the current background app tracking setting.\n\n" +
                            "Visible apps: Apps with a detected app window. This is similar to Task Manager's Apps group, but may not match it exactly.\n\n" +
                            "User processes: Processes running in the current signed-in user session. Processes without windows can be included.\n\n" +
                            "All detected records: Shows all runtime records that were detected or stored in the past.\n\n" +
                            "Runtime segment count is the number of merged overlapping or continuous runtime sessions. The lower list shows individual detected sessions before merging, so the row count can be different.",
                        DetailTrackingDisabledMessage: "Background app tracking is off, so new runtime records are not being collected. Details shows existing records only; Summary and Timeline current-app tracking can still continue.",
                        DetailTrackingDisabledOpenPreferences: "Open Preferences",
                        RunningOnly: "Running only",
                        App: "App",
                        Category: "Category",
                        Uncategorized: "Uncategorized",
                        Mixed: "Mixed",
                        SetCategory: "Set category",
                        CategoryUpdated: (appName, categoryName) => $"Changed {appName} category to {categoryName}.",
                        Start: "Start",
                        End: "End",
                        Duration: "Duration",
                        Status: "Status",
                        Type: "Type",
                        Pid: "PID",
                        FirstStartedAt: "First start",
                        FirstObservedAt: "First observed",
                        LastObservedAt: "Last observed",
                        ActiveUsageTime: "Active usage time",
                        IdleRecordedTime: "Idle recorded time",
                        IdleRecordedTimeTooltip: "ActiveLogbook records this time after no keyboard or mouse input has occurred for at least the configured idle threshold. It can include reading, watching video, waiting, or being away. Time before the idle threshold is reached is not included.",
                        ActiveRatio: "Active ratio",
                        SwitchCount: "Switches",
                        TotalActiveUsageTime: "Total active usage",
                        TopApp: "Top app",
                        TopAppTime: "Top app time",
                        Runtime: "Runtime",
                        ActualUsageRatio: "Actual usage ratio",
                        RuntimeSegmentCount: "Runtime segments",
                        ObservationBasis: "Observation basis",
                        WindowedApp: "Visible app",
                        UserProcess: "User process",
                        AllProcesses: "All processes",
                        HasData: "Has records",
                        NoData: "No records",
                        Active: "Active",
                        Idle: "Idle",
                        Untracked: "Not tracked",
                        TimePilotUntracked: "ActiveLogbook not running",
                        Running: "Running",
                        Ended: "Ended",
                        OutsideTrackingScope: "Outside tracking scope",
                        NoForegroundApp: "(none)",
                        ForegroundPrefix: "Foreground: ",
                        PerformancePrefix: "Performance: ",
                        CsvFilter: "CSV files (*.csv)|*.csv",
                        CsvExportTitle: "Export CSV",
                        ZipFilter: "ZIP files (*.zip)|*.zip",
                        RawDataExportTitle: "Export all raw data",
                        RawDataExportWarning: "Export all internal table CSV files as a ZIP for external analysis or data diagnostics, without a date range limit. This is not a restorable backup; use Create backup for that.\n\nThe ZIP can include app names, process names, executable paths, usage times and runtime records. Take care when sharing or storing it externally. Continue?",
                        DataBackupTitle: "ActiveLogbook backup",
                        DataRestoreTitle: "Restore from backup",
                        DataBackupWarning: "The backup file includes the usage database and settings. It can contain personal usage records, so be careful when storing or sharing it.\n\nCreate a backup?",
                        DataRestoreWarning: "Your current records will be replaced by this backup. Records added since the backup may be lost. If the backup includes settings, it also replaces your current settings.\nYou can create a safety backup before restoring.",
                        DataRestoreMissingDatabase: "This backup cannot be restored because timepilot.db is missing.",
                        DataRestoreInvalidBackup: detail => $"This file is not a valid ActiveLogbook backup or the backup is damaged.\n\n{detail}",
                        DataBackupReadmeTitle: "ActiveLogbook backup",
                        DataBackupReadmeCreatedAt: createdAt => $"Created at: {createdAt}",
                        DataBackupReadmePrivacyNotice: "This ZIP file contains the ActiveLogbook usage database and settings. It can include personal usage records such as app names, process names, executable paths, usage times, and runtime records. Be careful when storing or sharing it.",
                        DataBackupReadmeFileList: "Included files:",
                        RuntimeDiagnostics: "Runtime diagnostics",
                        Sponsor: "Sponsor...",
                        SponsorAboutMessage: "To support ActiveLogbook development, open Help > Sponsor to visit the GitHub Sponsors page.",
                        SponsorOpened: "Opened the sponsor page.",
                        SponsorOpenFailed: message => $"Could not open the sponsor page.\n\n{message}",
                        RuntimeDiagnosticsTitle: "ActiveLogbook runtime diagnostics",
                        RuntimeDiagnosticsNoHistory: "No previous runtime history is available yet.",
                        RuntimeDiagnosticsLastRun: "Most recent completed run",
                        RuntimeDiagnosticsStartedAt: value => $"Started: {value}",
                        RuntimeDiagnosticsEndedAt: value => $"Ended: {value}",
                        RuntimeDiagnosticsDuration: value => $"Duration: {value}",
                        RuntimeDiagnosticsShutdownReason: value => $"Shutdown reason: {value}",
                        RuntimeDiagnosticsRecentUnexpectedCount: (count, total) => $"Unexpected exits in last {total} runs: {count}",
                        RuntimeDiagnosticsHistory: "Recent run history",
                        RuntimeDiagnosticsHistoryItem: (startedAt, endedAt, reason, duration) => $"- {startedAt} ~ {endedAt} · {reason} · {duration}",
                        RuntimeDiagnosticsSystemEvents: "Recent Windows events",
                        RuntimeDiagnosticsSystemEventItem: (occurredAt, eventType, details) => $"- {occurredAt} · {eventType} · {details}",
                        RuntimeDiagnosticsNote: "Windows shutdown or restart is not treated as an unexpected exit. If unexpected exits repeat, check safe mode and performance diagnostics together.",
                        ShutdownReasonNormal: "Normal exit",
                        ShutdownReasonUnexpected: "Unexpected exit",
                        ShutdownReasonSystemShutdown: "Windows shutdown or restart",
                        ShutdownReasonClearData: "Restarted while clearing usage data",
                        ShutdownReasonRunning: "Running",
                        ShutdownReasonUnknown: "Unknown",
                        SystemEventLock: "Lock",
                        SystemEventUnlock: "Unlock",
                        SystemEventLogon: "Logon",
                        SystemEventLogoff: "Logoff",
                        SystemEventSuspend: "Suspend",
                        SystemEventResume: "Resume",
                        SystemEventTimePilotStart: "ActiveLogbook start",
                        SystemEventTimePilotExit: "ActiveLogbook exit",
                        AboutTitle: "About ActiveLogbook",
                        UsageRatioTooltip: "The share of this app within total active usage time for the selected period.",
                        RuntimeLastObservedTooltip: "The last time background app tracking actually observed this app.",
                        RuntimeDurationTooltip: "Running apps continue to increase from the current time; ended apps are calculated up to the last observed time.",
                        RuntimeActualUsageRatioTooltip: "The share of foreground active usage time within this app's runtime.",
                        RuntimeSegmentCountTooltip: "The number of merged overlapping or continuous runtime sessions. The lower list shows individual detected sessions before merging, so the row count can be different.",
                        RuntimeTrackingTypeTooltip: "Visible apps have a detected app window. This is similar to Task Manager's Apps group, but may not match it exactly.",
                        RuntimeStatusTooltip: "Shows running, ended, or outside tracking scope based on the current settings.",
                        RuntimeSegmentObservationTooltip: "Shows how each individual detected session was observed. A single app can include both visible app and user process sessions.",
                        RecordedDateCalendarTooltip: "Dates with records are shown in bold on the calendar.",
                        OpenWindow: "Open window",
                        UsageDataCleared: "Usage records were deleted.",
                        StartupPromptTitle: "ActiveLogbook startup",
                        StartupPromptMessage: "Run ActiveLogbook automatically when Windows starts?\n\nYou can change this later in Preferences.",
                        SafeModeTitle: "ActiveLogbook safe mode",
                        SafeModeMessage: "ActiveLogbook appears to have closed unexpectedly multiple times in a short period while risky background app tracking settings were enabled.\n\nSafe mode automatically disabled only background app tracking. Current app usage tracking and idle detection will continue to work.\n\nTo enable it again, go to Settings > Preferences and turn on background app tracking.",
                        SafeModeBalloonMessage: "Background app tracking was automatically disabled to avoid repeated unexpected exits.",
                        DuplicateInstanceMessage: "ActiveLogbook is already running. Check the tray icon.",
                        CsvExportCompleted: (count, directory) => $"Exported {count} CSV files.\n\n{directory}",
                        CsvExportFailed: message => $"CSV export failed.\n\n{message}",
                        RawDataExportCompleted: (filePath, count) => $"Exported {count} raw data files.\n\n{filePath}",
                        RawDataExportFailed: message => $"Raw data export failed.\n\n{message}",
                        DataBackupCompleted: (filePath, count) => $"Created the backup file. Included files: {count}\n\n{filePath}",
                        DataBackupFailed: message => $"Backup failed.\n\n{message}",
                        DataRestorePlan: (hasSettings, logCount, createdAt) =>
                            $"This backup includes the usage database{(hasSettings ? ", settings" : "")}{(logCount > 0 ? $", and {logCount} log file(s)" : "")}."
                            + (createdAt is { } value ? $"\nBackup created at: {value.ToLocalTime():yyyy-MM-dd HH:mm:ss}" : ""),
                        DataRestoreCompleted: (count, safetyBackupPath) => $"Restored from backup. Restored files: {count}\n\nSafety backup before restore:\n{safetyBackupPath}\n\nTo return to the state just before the restore, restore from this safety backup.",
                        DataRestoreCompletedWithoutSafetyBackup: count => $"Restored from backup. Restored files: {count}\n\nNo safety backup was created by your choice. There is no safety backup file for returning to the state just before this restore.",
                        DataRestoreFailed: message => $"Could not restore from backup.\n\n{message}",
                        DataRestoreAnalyzingBackup: "Checking the backup file...",
                        DataRestorePreparing: "Preparing to restore from backup...",
                        DataRestoreCreatingSafetyBackup: "Creating safety backup before restore...",
                        DataRestoreApplyingBackup: "Applying backup data...",
                        DataRestoreRestartingSession: "Restarting ActiveLogbook recording session..."),
                    new CsvText(
                        Date: "Date",
                        AppName: "App name",
                        Category: "Category",
                        ProcessName: "Process name",
                        ActiveUsageTime: "Active usage time",
                        OverallRatio: "Overall ratio",
                        SwitchCount: "Switch count",
                        FirstStartedAt: "First start",
                        LastObservedAt: "Last observed",
                        StartedAt: "Started at",
                        EndedAt: "Ended at",
                        StartTime: "Start time",
                        EndTime: "End time",
                        Duration: "Duration",
                        Status: "Status",
                        Runtime: "Runtime",
                        Running: "Running",
                        Ended: "Ended"),
                    new RawDataExportText(
                        ReadmeTitle: "ActiveLogbook raw data export",
                        ReadmePrivacyNotice: "This ZIP file contains all exported raw data without a date range limit. The data is close to ActiveLogbook's internal SQLite tables and can include personal usage records such as app names, process names, executable paths, usage times, and runtime segments. Be careful when storing or sharing it.",
                        ReadmeTableList: "Included CSV files and columns:"),
                    new PreferencesText(
                        Title: "Preferences",
                        GeneralTab: "General",
                        DataTab: "Data and backup",
                        LanguageLabel: "Display language",
                        KoreanWebSearchSuffixLabel: "Korean web search suffix",
                        RestoreDefault: "Default",
                        ResetSettings: "Reset settings...",
                        DevelopmentResetSettingsConfirmation: "Restore the behavior options in this dialog to their defaults? Automatic backups will be turned off.\n\nWindows startup settings cannot be changed in a development data session. Display language, backup folder and backup history will be kept. Usage records, app categories, backup files and window layouts will not be changed. Pending record deletion will be canceled.\n\nChanges apply only when you select Save. Select Cancel to keep your existing settings.",
                        ResetSettingsConfirmation: "Restore the behavior options in this dialog to their defaults? Windows startup will be turned on and automatic backups will be turned off.\n\nThe display language, backup folder and backup history will be kept. Usage records, app categories, backup files and window layouts will not be deleted or changed. Any pending record deletion will be canceled.\n\nChanges apply only when you select Save. Select Cancel to keep your existing settings.",
                        IdleThresholdLabel: "Idle threshold",
                        MinuteUnit: "min",
                        SecondUnit: "sec",
                        Minutes: minutes => minutes == 1 ? "1 min" : $"{minutes} min",
                        Seconds: seconds => seconds == 1 ? "1 sec" : $"{seconds} sec",
                        StartWithWindows: "Run when Windows starts",
                        StartupDisplayMode: "Startup display",
                        StartupDisplayModeTray: "Start in notification area",
                        StartupDisplayModeMainWindow: "Open the main window",
                        PerformanceDiagnostics: "Show performance diagnostics",
                        ProcessRuntimeGroup: "Background app tracking",
                        ProcessRuntimeTracking: "Track running app sessions",
                        ProcessRuntimeScope: "Tracking scope",
                        ProcessRuntimeScopeHelp: "?",
                        ProcessRuntimeScopeHelpTitle: "Background App Tracking Scope Help",
                        ProcessRuntimeScopeHelpCurrentSelection: (selection, description) => $"Current selection: {selection}\n\n{description}",
                        ProcessRuntimeScopeHelpMessage:
                            "All tracking scopes:\n\n" +
                            "Visible apps only: Tracks apps with a detected app window. This is similar to Task Manager's Apps group, but may not match it exactly.\n\n" +
                            "All user processes: Tracks processes running in the current signed-in user session. Background or tray apps without windows can be included.\n\n" +
                            "All processes: Tracks all running processes ActiveLogbook can access. Some system or service processes can be included, and performance cost and stored data can increase.\n\n" +
                            "Shorter check intervals or wider tracking scopes can increase CPU usage, battery drain, and stored data. If repeated unexpected exits are detected, safe mode may automatically disable background app tracking.",
                        ProcessRuntimeInterval: "Check interval",
                        ProcessRuntimeWarning: "Short check intervals can increase CPU usage, battery drain, and stored data.",
                        ProcessRuntimeDangerWarning: "Risky setting. If repeated unexpected exits are detected, background app tracking may be disabled on the next launch.",
                        DataManagementGroup: "Data management",
                        AutomaticBackupGroup: "External automatic backup",
                        AutomaticBackupEnabled: "Enable automatic backup",
                        AutomaticBackupFolder: "Backup folder",
                        ChooseAutomaticBackupFolder: "Browse...",
                        AutomaticBackupRetention: "Keep",
                        AutomaticBackupCopies: count => count == 1 ? "1 backup" : $"{count} backups",
                        AutomaticBackupPrivacy: "ZIP files containing private usage records are saved in the selected external folder.",
                        AutomaticBackupNeverRun: "No automatic backup has been created yet.",
                        AutomaticBackupLastSuccess: at => $"Last success: {at.ToLocalTime():yyyy-MM-dd HH:mm}",
                        AutomaticBackupLastFailure: at => $"Last failure: {at.ToLocalTime():yyyy-MM-dd HH:mm}",
                        AutomaticBackupFolderRequired: "Select a backup folder to enable automatic backup.",
                        AutomaticBackupFolderMustBeExternal: "The automatic backup folder must be outside the application data folder.",
                        AutomaticBackupFolderDialogDescription: "Select an external folder for ActiveLogbook automatic backups.",
                        DataManagementDescription: "Manage where records and settings are stored.",
                        OpenDataFolder: "Open folder",
                        InstallationInfo: "Installation and data info",
                        InstallationInfoTitle: "Installation and data information",
                        CopyInstallationInfo: "Copy",
                        InstallationInfoCopyFailed: message => $"Could not copy the information.\n\n{message}",
                        ClearUsageData: "Delete records",
                        ClearUsageDataPending: "Pending delete",
                        DataFolderOpenTitle: "Open data folder",
                        ClearUsageDataTitle: "Delete usage records",
                        ClearUsageDataMessage: "When you click Save, app usage records and timeline records will be deleted.\n\nPreferences and Windows startup settings will be kept.",
                        SponsorLink: "Sponsor ActiveLogbook development",
                        AdvancedTrackingTitle: "Advanced tracking settings",
                        WindowedAppsScope: "Visible apps only",
                        WindowedAppsScopeDescription: "Tracks apps with a detected app window. This is similar to Task Manager's Apps group, but may not match it exactly.",
                        UserProcessesScope: "All user processes",
                        UserProcessesScopeDescription: "Tracks processes running in the current signed-in user session. Background or tray apps without windows can be included.",
                        AllProcessesScope: "All processes",
                        AllProcessesScopeDescription: "Tracks all running processes ActiveLogbook can access. Some system or service processes can be included, and performance cost and stored data can increase.",
                        Custom: "Custom",
                        AllProcessesRiskMessage: "Tracking all processes at intervals shorter than 10 seconds may freeze or unexpectedly close ActiveLogbook depending on your environment.\n\nIf repeated unexpected exits happen shortly after launch with the same setting, background app tracking will be disabled on the next launch.\n\nSave this risky setting?",
                        UserProcessesRiskMessage: "Tracking all user processes every 5 seconds or less can significantly increase CPU usage and stored data.\n\nIf repeated unexpected exits happen shortly after launch with the same setting, background app tracking will be disabled on the next launch.\n\nSave this risky setting?",
                        AnyScopeRiskMessage: "Check intervals of 3 seconds or less can increase system load and stored data regardless of tracking scope.\n\nIf repeated unexpected exits happen shortly after launch with the same setting, background app tracking will be disabled on the next launch.\n\nSave this risky setting?",
                        DataFolderOpenFailed: message => $"Could not open the data folder.\n\n{message}",
                        BackupFolderOpenFailed: message => $"Could not open the backup folder.\n\n{message}",
                        SponsorOpenFailed: message => $"Could not open the sponsor page.\n\n{message}"),
                    new DateStatusText("Has records", "No records", "Not checked"),
                    new CalendarPickerText(
                        MonthTitle: month => month.ToString("MMMM yyyy", CultureInfo.CurrentCulture),
                        MonthName: month => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month),
                        DayNames: ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"]),
                    new SummaryPeriodText(
                        SpecificDate: "Specific date",
                        CustomRange: "Custom range",
                        CustomRangeTitle: "Summary Period",
                        CustomRangeButton: "Set period",
                        StartDate: "Start date",
                        EndDate: "End date",
                        InvalidCustomRange: "End date must be on or after start date.",
                        Today: date => $"Today ({date})",
                        Yesterday: date => $"Yesterday ({date})",
                        ThisWeek: weekStart => $"This week ({weekStart}~today)",
                        LastWeek: (weekStart, weekEnd) => $"Last week ({weekStart}~{weekEnd})",
                        ThisMonth: () => "This month (1st~today)",
                        LastMonth: (monthStart, monthEnd) => $"Last month ({monthStart}~{monthEnd})",
                        ThisYear: year => $"This year ({year}.01~today)",
                        LastYear: year => $"Last year ({year})"),
                    new TimelineText("In progress"),
                    new RuntimeCoverageText(
                        NotChecked: "Record status -",
                        Tooltip: "Record status is the share of recordable time in the selected period where ActiveLogbook actually recorded data.\n\nRecordable time is calculated from estimated Windows runtime after excluding sleep and lock ranges. During lock, system screens such as LockApp can be recorded, but the user is not considered able to operate normal apps.\n\nThis value is not active/idle time, focus, or a productivity score. Windows runtime, sleep, and lock ranges can be event-based or inferred, so they may differ from the actual system state.",
                        Coverage: ratio => string.Format(CultureInfo.CurrentCulture, "Record status {0:P1}", ratio),
                        Recordable: duration => $"Recordable {duration}",
                        Tracked: duration => $"Counted recorded time {duration}",
                        Missing: duration => $"Missing {duration}",
                        LongestMissing: duration => $"Longest missing {duration}",
                        SleepExcluded: duration => $"Sleep excluded {duration}",
                        LockExcluded: duration => $"Lock excluded {duration}",
                        BootBeforeTimePilot: duration => $"Before ActiveLogbook after boot {duration}"));
            }
        }

        private sealed record CommonText(string Yes, string No, string Ok, string Save, string Cancel, string Apply);

        private sealed record MainText(
            string FileMenu,
            string ExportCsv,
            string ExportRawData,
            string CreateDataBackup,
            string RestoreDataBackup,
            string Exit,
            string SettingsMenu,
            string Preferences,
            string HelpMenu,
            string About,
            string SummaryTab,
            string DetailTab,
            string TimelineTab,
            string WindowsRuntimeTrack,
            string CategorySummaryTrack,
            string ActivityTimelineTrack,
            string TimelineFullDay,
            string TimelineCategoryBucket,
            string TimelineCategoryBucketAll,
            Func<int, string> TimelineCategoryBucketMinutes,
            Func<int, string> TimelineCategoryBucketHours,
            string TimelineCategoryRecordedActiveBasis,
            string TimelineCategoryDistributed,
            Func<string, double, bool, string> TimelineOverallCategoryLabel,
            string TimelinePreviousView,
            string TimelinePreviousRange,
            string TimelineNextRange,
            string TimelineResetView,
            string TimelineZoomOut,
            string TimelineZoomIn,
            string TimelinePanPrevious,
            string TimelinePanNext,
            string TimelineHelp,
            string TimelineHelpTitle,
            string TimelineHelpMessage,
            Func<string, string> TimelineViewRange,
            string ShowInTimeline,
            string HighlightInTimeline,
            string TimelineHighlightHint,
            string SummaryTimelineHighlightHint,
            Func<string, string, double, int, string> SummaryIdleAnalysis,
            string SummaryIdleAnalysisTooltip,
            Func<string, string> IdleThresholdAtDetection,
            string ClearTimelineHighlight,
            Func<string, string> TimelineHighlight,
            Func<string, double, int, int, string, string> TimelineHighlightSummary,
            string TimelineHighlightSummaryTooltip,
            string Period,
            string Date,
            string Calendar,
            string Today,
            string NotChecked,
            string CurrentTrackingScopeOnly,
            string DetailRuntimeFilter,
            string DetailFilterSummaryApps,
            string DetailFilterCurrentScope,
            string DetailFilterVisibleApps,
            string DetailFilterUserProcesses,
            string DetailFilterAllRecords,
            string DetailDescription,
            string DetailHelp,
            string DetailHelpTitle,
            Func<string, string, string> DetailHelpCurrentSelection,
            string DetailFilterSummaryAppsDescription,
            string DetailFilterCurrentScopeDescription,
            string DetailFilterVisibleAppsDescription,
            string DetailFilterUserProcessesDescription,
            string DetailFilterAllRecordsDescription,
            string DetailHelpMessage,
            string DetailTrackingDisabledMessage,
            string DetailTrackingDisabledOpenPreferences,
            string RunningOnly,
            string App,
            string Category,
            string Uncategorized,
            string Mixed,
            string SetCategory,
            Func<string, string, string> CategoryUpdated,
            string Start,
            string End,
            string Duration,
            string Status,
            string Type,
            string Pid,
            string FirstStartedAt,
            string FirstObservedAt,
            string LastObservedAt,
            string ActiveUsageTime,
            string IdleRecordedTime,
            string IdleRecordedTimeTooltip,
            string ActiveRatio,
            string SwitchCount,
            string TotalActiveUsageTime,
            string TopApp,
            string TopAppTime,
            string Runtime,
            string ActualUsageRatio,
            string RuntimeSegmentCount,
            string ObservationBasis,
            string WindowedApp,
            string UserProcess,
            string AllProcesses,
            string HasData,
            string NoData,
            string Active,
            string Idle,
            string Untracked,
            string TimePilotUntracked,
            string Running,
            string Ended,
            string OutsideTrackingScope,
            string NoForegroundApp,
            string ForegroundPrefix,
            string PerformancePrefix,
            string CsvFilter,
            string CsvExportTitle,
            string ZipFilter,
            string RawDataExportTitle,
            string RawDataExportWarning,
            string DataBackupTitle,
            string DataRestoreTitle,
            string DataBackupWarning,
            string DataRestoreWarning,
            string DataRestoreMissingDatabase,
            Func<string, string> DataRestoreInvalidBackup,
            string DataBackupReadmeTitle,
            Func<string, string> DataBackupReadmeCreatedAt,
            string DataBackupReadmePrivacyNotice,
            string DataBackupReadmeFileList,
            string RuntimeDiagnostics,
            string Sponsor,
            string SponsorAboutMessage,
            string SponsorOpened,
            Func<string, string> SponsorOpenFailed,
            string RuntimeDiagnosticsTitle,
            string RuntimeDiagnosticsNoHistory,
            string RuntimeDiagnosticsLastRun,
            Func<string, string> RuntimeDiagnosticsStartedAt,
            Func<string, string> RuntimeDiagnosticsEndedAt,
            Func<string, string> RuntimeDiagnosticsDuration,
            Func<string, string> RuntimeDiagnosticsShutdownReason,
            Func<int, int, string> RuntimeDiagnosticsRecentUnexpectedCount,
            string RuntimeDiagnosticsHistory,
            Func<string, string, string, string, string> RuntimeDiagnosticsHistoryItem,
            string RuntimeDiagnosticsSystemEvents,
            Func<string, string, string, string> RuntimeDiagnosticsSystemEventItem,
            string RuntimeDiagnosticsNote,
            string ShutdownReasonNormal,
            string ShutdownReasonUnexpected,
            string ShutdownReasonSystemShutdown,
            string ShutdownReasonClearData,
            string ShutdownReasonRunning,
            string ShutdownReasonUnknown,
            string SystemEventLock,
            string SystemEventUnlock,
            string SystemEventLogon,
            string SystemEventLogoff,
            string SystemEventSuspend,
            string SystemEventResume,
            string SystemEventTimePilotStart,
            string SystemEventTimePilotExit,
            string AboutTitle,
            string UsageRatioTooltip,
            string RuntimeLastObservedTooltip,
            string RuntimeDurationTooltip,
            string RuntimeActualUsageRatioTooltip,
            string RuntimeSegmentCountTooltip,
            string RuntimeTrackingTypeTooltip,
            string RuntimeStatusTooltip,
            string RuntimeSegmentObservationTooltip,
            string RecordedDateCalendarTooltip,
            string OpenWindow,
            string UsageDataCleared,
            string StartupPromptTitle,
            string StartupPromptMessage,
            string SafeModeTitle,
            string SafeModeMessage,
            string SafeModeBalloonMessage,
            string DuplicateInstanceMessage,
            Func<int, string?, string> CsvExportCompleted,
            Func<string, string> CsvExportFailed,
            Func<string, int, string> RawDataExportCompleted,
            Func<string, string> RawDataExportFailed,
            Func<string, int, string> DataBackupCompleted,
            Func<string, string> DataBackupFailed,
            Func<bool, int, DateTimeOffset?, string> DataRestorePlan,
            Func<int, string, string> DataRestoreCompleted,
            Func<int, string> DataRestoreCompletedWithoutSafetyBackup,
            Func<string, string> DataRestoreFailed,
            string DataRestoreAnalyzingBackup,
            string DataRestorePreparing,
            string DataRestoreCreatingSafetyBackup,
            string DataRestoreApplyingBackup,
            string DataRestoreRestartingSession);

        private sealed record CsvText(
            string Date,
            string AppName,
            string Category,
            string ProcessName,
            string ActiveUsageTime,
            string OverallRatio,
            string SwitchCount,
            string FirstStartedAt,
            string LastObservedAt,
            string StartedAt,
            string EndedAt,
            string StartTime,
            string EndTime,
            string Duration,
            string Status,
            string Runtime,
            string Running,
            string Ended);

        private sealed record RawDataExportText(
            string ReadmeTitle,
            string ReadmePrivacyNotice,
            string ReadmeTableList);

        private sealed record PreferencesText(
            string Title,
            string GeneralTab,
            string DataTab,
            string LanguageLabel,
            string KoreanWebSearchSuffixLabel,
            string RestoreDefault,
            string ResetSettings,
            string DevelopmentResetSettingsConfirmation,
            string ResetSettingsConfirmation,
            string IdleThresholdLabel,
            string MinuteUnit,
            string SecondUnit,
            Func<int, string> Minutes,
            Func<int, string> Seconds,
            string StartWithWindows,
            string StartupDisplayMode,
            string StartupDisplayModeTray,
            string StartupDisplayModeMainWindow,
            string PerformanceDiagnostics,
            string ProcessRuntimeGroup,
            string ProcessRuntimeTracking,
            string ProcessRuntimeScope,
            string ProcessRuntimeScopeHelp,
            string ProcessRuntimeScopeHelpTitle,
            Func<string, string, string> ProcessRuntimeScopeHelpCurrentSelection,
            string ProcessRuntimeScopeHelpMessage,
            string ProcessRuntimeInterval,
            string ProcessRuntimeWarning,
            string ProcessRuntimeDangerWarning,
            string DataManagementGroup,
            string AutomaticBackupGroup,
            string AutomaticBackupEnabled,
            string AutomaticBackupFolder,
            string ChooseAutomaticBackupFolder,
            string AutomaticBackupRetention,
            Func<int, string> AutomaticBackupCopies,
            string AutomaticBackupPrivacy,
            string AutomaticBackupNeverRun,
            Func<DateTimeOffset, string> AutomaticBackupLastSuccess,
            Func<DateTimeOffset, string> AutomaticBackupLastFailure,
            string AutomaticBackupFolderRequired,
            string AutomaticBackupFolderMustBeExternal,
            string AutomaticBackupFolderDialogDescription,
            string DataManagementDescription,
            string OpenDataFolder,
            string InstallationInfo,
            string InstallationInfoTitle,
            string CopyInstallationInfo,
            Func<string, string> InstallationInfoCopyFailed,
            string ClearUsageData,
            string ClearUsageDataPending,
            string DataFolderOpenTitle,
            string ClearUsageDataTitle,
            string ClearUsageDataMessage,
            string SponsorLink,
            string AdvancedTrackingTitle,
            string WindowedAppsScope,
            string WindowedAppsScopeDescription,
            string UserProcessesScope,
            string UserProcessesScopeDescription,
            string AllProcessesScope,
            string AllProcessesScopeDescription,
            string Custom,
            string AllProcessesRiskMessage,
            string UserProcessesRiskMessage,
            string AnyScopeRiskMessage,
            Func<string, string> DataFolderOpenFailed,
            Func<string, string> BackupFolderOpenFailed,
            Func<string, string> SponsorOpenFailed);

        private sealed record DateStatusText(string HasData, string NoData, string NotChecked);

        private sealed record CalendarPickerText(
            Func<DateTime, string> MonthTitle,
            Func<int, string> MonthName,
            IReadOnlyList<string> DayNames);

        private sealed record SummaryPeriodText(
            string SpecificDate,
            string CustomRange,
            string CustomRangeTitle,
            string CustomRangeButton,
            string StartDate,
            string EndDate,
            string InvalidCustomRange,
            Func<string, string> Today,
            Func<string, string> Yesterday,
            Func<string, string> ThisWeek,
            Func<string, string, string> LastWeek,
            Func<string> ThisMonth,
            Func<string, string, string> LastMonth,
            Func<int, string> ThisYear,
            Func<int, string> LastYear);

        private sealed record TimelineText(string InProgress);

        private sealed record RuntimeCoverageText(
            string NotChecked,
            string Tooltip,
            Func<double, string> Coverage,
            Func<string, string> Recordable,
            Func<string, string> Tracked,
            Func<string, string> Missing,
            Func<string, string> LongestMissing,
            Func<string, string> SleepExcluded,
            Func<string, string> LockExcluded,
            Func<string, string> BootBeforeTimePilot);
    }
}
