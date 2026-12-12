using System.Diagnostics;
using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms
{
    public partial class Form1
    {
        private event Action? AutomaticBackupStatusChanged;

        private (bool ShouldCheck, DateTimeOffset NextCheckAt) PlanAutomaticBackup(DateTimeOffset now) =>
            AutomaticBackupSchedule.Plan(now, settings.AutomaticBackupLocalMinute, TimeZoneInfo.Local,
                AutomaticBackupCheckInterval, settings.AutomaticBackupLastFailureAt);

        private async Task TryRunAutomaticBackupAsync(bool forceCheck = false)
        {
            var now = DateTimeOffset.UtcNow;
            if (!forceCheck && nextAutomaticBackupCheckAt is { } nextCheck && now < nextCheck)
                return;

            var plan = PlanAutomaticBackup(now);
            nextAutomaticBackupCheckAt = plan.NextCheckAt;
            if (isClosing
                || isAutomaticBackupRunning
                || !plan.ShouldCheck
                || isBackupRemovalOpen
                || isCategoryTransferOpen
                || isExportRunning
                || isRestorePreparationRunning
                || !settings.AutomaticBackupEnabled
                || string.IsNullOrWhiteSpace(settings.AutomaticBackupDirectory))
            {
                if (plan.ShouldCheck && settings.AutomaticBackupLocalMinute is not null
                    && settings.AutomaticBackupEnabled && !string.IsNullOrWhiteSpace(settings.AutomaticBackupDirectory)
                    && !isClosing)
                {
                    var retryAt = now.AddMinutes(1);
                    if (retryAt < plan.NextCheckAt)
                        nextAutomaticBackupCheckAt = retryAt;
                }
                AutomaticBackupStatusChanged?.Invoke();
                return;
            }

            isAutomaticBackupRunning = true;
            try
            {
                AutomaticBackupStatusChanged?.Invoke();
                var backupDirectory = settings.AutomaticBackupDirectory;
                var retentionCount = settings.AutomaticBackupRetentionCount;
                var lastSuccessAt = settings.AutomaticBackupLastSuccessAt;
                var result = await Task.Run(() => new AutomaticBackupService().CreateIfDue(
                    backupDirectory,
                    retentionCount,
                    now,
                    lastSuccessAt));

                if (result.Kind == AutomaticBackupResultKind.Created
                    && result.BackupPath is { } backupPath)
                {
                    settings.RecordAutomaticBackupSuccess(DateTimeOffset.UtcNow, backupPath);
                    TryRecordExternalBackup(backupPath, DateTimeOffset.UtcNow);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Automatic backup failed: {ex}");
                try
                {
                    var failedAt = DateTimeOffset.UtcNow;
                    settings.RecordAutomaticBackupFailure(failedAt, ex.Message);
                    if (settings.AutomaticBackupLocalMinute is not null)
                        nextAutomaticBackupCheckAt = PlanAutomaticBackup(failedAt).NextCheckAt;
                }
                catch (Exception settingsException)
                {
                    Debug.WriteLine($"Failed to save automatic backup status: {settingsException}");
                }
            }
            finally
            {
                isAutomaticBackupRunning = false;
                AutomaticBackupStatusChanged?.Invoke();
            }
        }
    }
}
