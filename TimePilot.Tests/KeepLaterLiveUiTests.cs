using System.Runtime.ExceptionServices;
using TimePilot.WinForms;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class KeepLaterLiveUiTests
{
    [Fact]
    public void CancelingAnOwnedRestoreDialogLeavesTheSameChooserOpenUntilCompletion()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var plan = new DataBackupRestorePlan(true, true, 0, null, DataBackupRecordCounts.Empty, null);
                var fullAttempts = 0;
                var keepAttempts = 0;
                var chooserStayedOpen = false;
                using var chooser = new RestoreModeChoiceForm(UiLanguage.Korean, plan, allowKeepLater: true,
                    restoreFromBackup: owner =>
                    {
                        fullAttempts++;
                        var selection = Assert.IsType<RestoreModeChoiceForm>(owner);
                        using var confirmation = new RestoreSafetyBackupChoiceForm(UiLanguage.Korean);
                        confirmation.Shown += (_, _) =>
                        {
                            chooserStayedOpen = selection.Visible && !Find<Button>(selection, "continueFullRestore").Enabled;
                            confirmation.BeginInvoke((Action)confirmation.Close);
                        };
                        Assert.NotEqual(DialogResult.OK, confirmation.ShowDialog(owner));
                        return Task.FromResult(RestoreAttemptOutcome.ReturnToModes);
                    },
                    restoreKeepLater: _ => Task.FromResult(++keepAttempts == 1
                        ? RestoreAttemptOutcome.ReturnToModes : RestoreAttemptOutcome.Finished));
                chooser.Show();
                var handle = chooser.Handle;
                var full = Find<RadioButton>(chooser, "restoreModeFullReplace");
                var keep = Find<RadioButton>(chooser, "restoreModeKeepLater");
                var next = Find<Button>(chooser, "continueFullRestore");
                full.Checked = true;
                chooser.ContinueSelectedModeAsync().GetAwaiter().GetResult();
                Assert.True(chooserStayedOpen);
                Assert.True(chooser.Visible && full.Checked && next.Enabled);
                Assert.Equal(handle, chooser.Handle);
                Assert.Equal(DialogResult.None, chooser.DialogResult);
                keep.Checked = true;
                chooser.ContinueSelectedModeAsync().GetAwaiter().GetResult();
                Assert.Equal(DialogResult.None, chooser.DialogResult);
                Assert.True(keep.Checked && next.Enabled);
                Assert.Equal(RestoreModeChoice.Cancel, chooser.Choice);
                chooser.ContinueSelectedModeAsync().GetAwaiter().GetResult();
                Assert.Equal(1, fullAttempts);
                Assert.Equal(2, keepAttempts);
                Assert.Equal(DialogResult.OK, chooser.DialogResult);
                Assert.Equal(RestoreModeChoice.KeepLater, chooser.Choice);
            }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ChooserEnablesKeepLaterAndFinalReviewRequiresConsent(int language)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var f = new CategoryImportFixture();
                KeepLaterStagingBuilderTests.Populate(f);
                var package = KeepLaterLiveRestoreTests.Package(f);
                var sourceHash = f.Hash(f.TargetDb);
                var backupOption = Assert.Single(package.BackupAppOptions);
                using (var targetForm = new RestoreAppTargetForm(Assert.Single(package.AppReview), [backupOption], language == (int)UiLanguage.English))
                {
                    targetForm.Show();
                    Assert.Null(targetForm.SelectedTarget);
                    Find<ComboBox>(targetForm, "backupAppTargets").SelectedIndex = 0;
                    Assert.Equal(backupOption, targetForm.SelectedTarget);
                    Assert.Equal(DialogResult.Cancel, Assert.IsType<Button>(targetForm.AcceptButton).DialogResult);
                }
                var plan = new DataBackupRestorePlan(true, true, 0, null, DataBackupRecordCounts.Empty, null);
                using (var choice = new RestoreModeChoiceForm((UiLanguage)language, plan, allowKeepLater: true))
                {
                    choice.Show();
                    var keep = Find<RadioButton>(choice, "restoreModeKeepLater");
                    Assert.Contains(language == (int)UiLanguage.English ? "after the backup time" : "백업 생성 시각 이후", keep.Text);
                    Assert.False(keep.Checked);
                    Assert.False(Find<RadioButton>(choice, "restoreModeFullReplace").Checked);
                    Assert.False(Find<Button>(choice, "continueFullRestore").Enabled);
                    Assert.False(Find<Button>(choice, "analyzeRestore").Visible);
                    Assert.True(keep.Enabled);
                    keep.Checked = true;
                    Assert.False(Find<RadioButton>(choice, "restoreModeFullReplace").Checked);
                    var next = Find<Button>(choice, "continueFullRestore");
                    next.PerformClick();
                    Assert.Equal(RestoreModeChoice.KeepLater, choice.Choice);
                }
                using (var analysis = new KeepLaterLiveReviewForm(package with { ResultPath = "" }, (UiLanguage)language, requestBackupChoice: true))
                {
                    analysis.Show();
                    Assert.Contains(language == (int)UiLanguage.English ? "Backup creation time" : "백업 생성 시각", Find<TextBox>(analysis, "liveRestoreSummary").Text);
                    Assert.True(analysis.CreateExternalBackup);
                    Find<CheckBox>(analysis, "createExternalRestoreBackup").Checked = false;
                    Assert.False(analysis.CreateExternalBackup);
                    Find<CheckBox>(analysis, "confirmKeepLaterPolicy").Checked = true;
                    Assert.True(Find<Button>(analysis, "applyKeepLaterRestore").Enabled);
                }
                using (var review = new KeepLaterLiveReviewForm(package, (UiLanguage)language))
                {
                    review.Show();
                    var apply = Find<Button>(review, "applyKeepLaterRestore");
                    Assert.False(apply.Enabled);
                    Assert.True(Find<TextBox>(review, "liveRestoreDetails").ReadOnly);
                    var appGrid = Find<DataGridView>(review, "restoreAppGrid");
                    var filter = Find<ComboBox>(review, "restoreAppGridFilter");
                    Assert.True(appGrid.ReadOnly);
                    Assert.Equal(1, appGrid.RowCount);
                    filter.SelectedIndex = 1;
                    Assert.Equal(0, appGrid.RowCount);
                    filter.SelectedIndex = 3;
                    Assert.Equal(1, appGrid.RowCount);
                    Assert.Equal("current-app", appGrid.Rows[0].Cells[0].Value);
                    Assert.False(Find<Button>(review, "resolveRestoreApp").Enabled);
                    Find<CheckBox>(review, "confirmKeepLaterPolicy").Checked = true;
                    Assert.True(apply.Enabled);
                    Assert.NotSame(apply, review.AcceptButton);
                    Application.DoEvents();
                    var folder = Environment.GetEnvironmentVariable("TIMEPILOT_TEST_SCREENSHOTS");
                    if (folder is not null && Directory.Exists(folder))
                    {
                        using var bitmap = new Bitmap(review.Width, review.Height);
                        review.DrawToBitmap(bitmap, new Rectangle(0, 0, review.Width, review.Height));
                        bitmap.Save(Path.Combine(folder, $"keep-later-live-review-{language}.png"));
                    }
                    review.Close();
                    Assert.NotEqual(DialogResult.OK, review.DialogResult);
                }
                using (var blocked = new KeepLaterLiveReviewForm(package with { Preparation = package.Preparation.WithSettingsChoice(RestoreSettingsChoice.Unspecified) }, (UiLanguage)language))
                {
                    blocked.Show();
                    Find<CheckBox>(blocked, "confirmKeepLaterPolicy").Checked = true;
                    Assert.False(Find<Button>(blocked, "applyKeepLaterRestore").Enabled);
                }
                Assert.Equal(sourceHash, f.Hash(f.TargetDb));
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    private static T Find<T>(Form form, string name) where T : Control => Assert.IsType<T>(Assert.Single(form.Controls.Find(name, true)));
}
