using System.Runtime.ExceptionServices;
using TimePilot.WinForms;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests
{
    public sealed class PreferencesFormLayoutTests
    {
        [Fact]
        public void PreferencesForm_KeepsGeneralAndBackupControlsInsideTabs()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                var root = Path.Combine(Path.GetTempPath(), $"TimePilotPreferences-{Guid.NewGuid():N}");
                try
                {
                    var settings = AppSettings.Load(Path.Combine(root, "settings.json"));
                    settings.SetAutomaticBackup(true, Path.Combine(root, "external"), 14);
                    Directory.CreateDirectory(settings.AutomaticBackupDirectory!);
                    using var form = new PreferencesForm(settings);
                    using var folderDialog = form.CreateAutomaticBackupFolderDialog();
                    Assert.Equal(settings.AutomaticBackupDirectory, folderDialog.InitialDirectory);
                    Assert.Equal(settings.AutomaticBackupDirectory, folderDialog.SelectedPath);
                    Assert.True(folderDialog.ShowNewFolderButton);
                    Assert.True(folderDialog.UseDescriptionForTitle);
                    Assert.Equal(UiText.Preferences.AutomaticBackupFolderDialogDescription, folderDialog.Description);
                    Directory.Delete(settings.AutomaticBackupDirectory!);
                    using var missingFolderDialog = form.CreateAutomaticBackupFolderDialog();
                    Assert.Empty(missingFolderDialog.InitialDirectory);
                    Assert.Empty(missingFolderDialog.SelectedPath);
                    form.Show();
                    Application.DoEvents();

                    var tabControl = Assert.Single(form.Controls.OfType<TabControl>());
                    Assert.Equal(2, tabControl.TabPages.Count);
                    Assert.Equal(new Size(470, 565), form.ClientSize);

                    var generalTab = tabControl.TabPages[0];
                    var dataTab = tabControl.TabPages[1];
                    tabControl.SelectedTab = generalTab;
                    _ = generalTab.Handle;
                    tabControl.PerformLayout();
                    Assert.Single(generalTab.Controls.OfType<GroupBox>());
                    Assert.Equal(2, dataTab.Controls.OfType<GroupBox>().Count());
                    AssertControlsFit(generalTab);
                    var suffixInput = Assert.IsType<TextBox>(
                        Assert.Single(generalTab.Controls.Find("koreanWebSearchSuffixTextBox", false)));
                    Assert.Equal(settings.KoreanWebSearchSuffix, suffixInput.Text);
                    tabControl.SelectedTab = dataTab;
                    _ = dataTab.Handle;
                    tabControl.PerformLayout();
                    AssertControlsFit(dataTab);
                    var backupGroup = Assert.IsType<GroupBox>(
                        Assert.Single(dataTab.Controls.Find("automaticBackupGroupBox", false)));
                    AssertControlsFit(backupGroup);

                    var next = Assert.IsType<Label>(
                        Assert.Single(backupGroup.Controls.Find("automaticBackupNextCheckLabel", false)));
                    var result = Assert.IsType<LinkLabel>(
                        Assert.Single(backupGroup.Controls.Find("automaticBackupResultLink", false)));
                    var help = Assert.IsType<Button>(
                        Assert.Single(backupGroup.Controls.Find("automaticBackupHelpButton", false)));
                    Assert.Equal("?", help.Text);
                    Assert.Contains(UiText.Preferences.AutomaticBackupModesHelp, form.GetAutomaticBackupDetails(help));
                    Assert.Contains(UiText.Preferences.AutomaticBackupPrivacy, form.GetAutomaticBackupDetails(help));
                    Assert.Equal(UiText.Preferences.AutomaticBackupNextCheckPending, next.Text);
                    Assert.Equal(UiText.Preferences.AutomaticBackupNeverRun, result.Text);
                    Assert.False(result.TabStop);

                    var backupAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
                    settings.RecordAutomaticBackupSuccess(backupAt, "previous.zip");
                    settings.RecordAutomaticBackupFailure(backupAt.AddHours(1), "Drive unavailable");
                    form.UpdateAutomaticBackupStatus(settings, backupAt.AddHours(2), false);
                    Assert.Equal(UiText.Preferences.AutomaticBackupNextCheck(backupAt.AddHours(2)), next.Text);
                    Assert.Equal(UiText.Preferences.AutomaticBackupLastFailure(backupAt.AddHours(1)), result.Text);
                    Assert.True(result.TabStop);
                    Assert.Contains("previous.zip", form.GetAutomaticBackupDetails(result));
                    Assert.Contains("Drive unavailable", form.GetAutomaticBackupDetails(result));

                    form.UpdateAutomaticBackupStatus(settings, backupAt.AddHours(2), true);
                    Assert.Equal(UiText.Preferences.AutomaticBackupChecking, next.Text);
                    settings.RecordAutomaticBackupSuccess(backupAt.AddHours(2), "new.zip");
                    form.UpdateAutomaticBackupStatus(settings, backupAt.AddHours(3), false);
                    Assert.Equal(UiText.Preferences.AutomaticBackupLastSuccess(backupAt.AddHours(2)), result.Text);
                    Assert.Contains("new.zip", form.GetAutomaticBackupDetails(result));
                    Assert.DoesNotContain("Drive unavailable", form.GetAutomaticBackupDetails(result));

                    settings.SetAutomaticBackup(false, settings.AutomaticBackupDirectory, 14);
                    form.UpdateAutomaticBackupStatus(settings, backupAt.AddHours(3), false);
                    Assert.Equal(UiText.Preferences.AutomaticBackupNoSchedule, next.Text);
                    Assert.Contains("new.zip", form.GetAutomaticBackupDetails(result));

                    var mode = Assert.IsType<ComboBox>(
                        Assert.Single(backupGroup.Controls.Find("automaticBackupModeComboBox", false)));
                    var time = Assert.IsType<DateTimePicker>(
                        Assert.Single(backupGroup.Controls.Find("automaticBackupTimePicker", false)));
                    var enabled = Assert.IsType<CheckBox>(
                        Assert.Single(backupGroup.Controls.Find("automaticBackupCheckBox", false)));
                    Assert.Equal(0, mode.SelectedIndex);
                    Assert.Equal(UiText.Preferences.AutomaticBackupModeAutomatic, mode.SelectedItem);
                    Assert.Equal(UiText.Preferences.AutomaticBackupModesHelp, form.GetAutomaticBackupDetails(mode));
                    Assert.False(time.Enabled);
                    mode.SelectedIndex = 1;
                    Assert.Equal(UiText.Preferences.AutomaticBackupModeScheduled, mode.SelectedItem);
                    Assert.True(time.Enabled);
                    enabled.Checked = false;
                    Assert.False(mode.Enabled);
                    Assert.False(time.Enabled);
                    enabled.Checked = true;
                    Assert.True(time.Enabled);
                    form.RestoreDefaultPreferences();
                    Assert.Equal(0, mode.SelectedIndex);
                    Assert.False(time.Enabled);
                    Assert.Equal(new TimeSpan(9, 0, 0), time.Value.TimeOfDay);

                    enabled.Checked = true;
                    mode.SelectedIndex = 1;
                    time.Value = DateTime.Today.AddHours(17).AddMinutes(25);
                    var save = Assert.IsType<Button>(Assert.Single(form.Controls.Find("okButton", true)));
                    save.PerformClick();
                    Assert.Equal(DialogResult.OK, form.DialogResult);
                    Assert.Equal(17 * 60 + 25, form.AutomaticBackupLocalMinute);
                    Assert.Null(settings.AutomaticBackupLocalMinute);
                    settings.SetAutomaticBackup(form.AutomaticBackupEnabled, form.AutomaticBackupDirectory,
                        form.AutomaticBackupRetentionCount, form.AutomaticBackupLocalMinute);
                    using var reopened = new PreferencesForm(AppSettings.Load(Path.Combine(root, "settings.json")));
                    var reopenedMode = Assert.IsType<ComboBox>(
                        Assert.Single(reopened.Controls.Find("automaticBackupModeComboBox", true)));
                    var reopenedTime = Assert.IsType<DateTimePicker>(
                        Assert.Single(reopened.Controls.Find("automaticBackupTimePicker", true)));
                    Assert.Equal(1, reopenedMode.SelectedIndex);
                    Assert.Equal(new TimeSpan(17, 25, 0), reopenedTime.Value.TimeOfDay);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    if (Directory.Exists(root))
                        Directory.Delete(root, recursive: true);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }

        [Theory]
        [InlineData(" 사용법 ", "사용법")]
        [InlineData("", "")]
        public void PreferencesForm_SaveReturnsEditedSearchSuffix(string editedText, string expected)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                var root = Path.Combine(Path.GetTempPath(), $"TimePilotPreferences-{Guid.NewGuid():N}");
                try
                {
                    var settings = AppSettings.Load(Path.Combine(root, "settings.json"));
                    using var form = new PreferencesForm(settings);
                    form.Show();
                    Application.DoEvents();
                    var input = Assert.IsType<TextBox>(
                        Assert.Single(form.Controls.Find("koreanWebSearchSuffixTextBox", true)));
                    input.Text = editedText;
                    var saveButton = Assert.IsType<Button>(
                        Assert.Single(form.Controls.Find("okButton", true)));
                    saveButton.PerformClick();

                    Assert.Equal(DialogResult.OK, form.DialogResult);
                    Assert.Equal(expected, form.KoreanWebSearchSuffix);
                    Assert.Equal("이란", settings.KoreanWebSearchSuffix);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    if (Directory.Exists(root))
                        Directory.Delete(root, recursive: true);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }

        [Fact]
        public void PreferencesForm_OpenBackupFolderUsesUnsavedPathEvenWhenBackupsAreDisabled()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                var root = Path.Combine(Path.GetTempPath(), $"TimePilotPreferences-{Guid.NewGuid():N}");
                try
                {
                    var original = Path.Combine(root, "original");
                    var replacement = Path.Combine(root, "replacement");
                    Directory.CreateDirectory(original);
                    Directory.CreateDirectory(replacement);
                    var settings = AppSettings.Load(Path.Combine(root, "settings.json"));
                    settings.SetAutomaticBackup(false, original, 14);
                    using var form = new PreferencesForm(settings);
                    form.Show();
                    var tabs = Assert.Single(form.Controls.OfType<TabControl>());
                    tabs.SelectedIndex = 1;
                    Application.DoEvents();
                    var path = Assert.IsType<TextBox>(
                        Assert.Single(form.Controls.Find("automaticBackupDirectoryTextBox", true)));
                    var open = Assert.IsType<Button>(
                        Assert.Single(form.Controls.Find("openAutomaticBackupFolderButton", true)));
                    Assert.True(open.Enabled);
                    path.Text = replacement;
                    Assert.True(open.Enabled);
                    using var picker = form.CreateAutomaticBackupFolderDialog();
                    Assert.Equal(replacement, picker.InitialDirectory);
                    Assert.Equal(original, settings.AutomaticBackupDirectory);
                    path.Text = Path.Combine(root, "missing");
                    Assert.False(open.Enabled);
                    path.Text = string.Empty;
                    Assert.False(open.Enabled);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    if (Directory.Exists(root))
                        Directory.Delete(root, recursive: true);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static void AssertControlsFit(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                Assert.True(control.Left >= 0, $"{control.Name} extends past the left edge.");
                Assert.True(control.Top >= 0, $"{control.Name} extends past the top edge.");
                Assert.True(
                    control.Right <= parent.ClientSize.Width,
                    $"{control.Name} extends past the right edge ({control.Right} > {parent.ClientSize.Width}).");
                Assert.True(
                    control.Bottom <= parent.ClientSize.Height,
                    $"{control.Name} extends past the bottom edge ({control.Bottom} > {parent.ClientSize.Height}).");
            }
        }
    }
}
