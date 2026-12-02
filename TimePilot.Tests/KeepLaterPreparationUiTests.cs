using System.Diagnostics;
using System.Runtime.ExceptionServices;
using TimePilot.WinForms;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class KeepLaterPreparationUiTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WorkspaceActionRequiresChoiceAndConfirmationAndCannotRunTwice(int language)
    {
        InSta(() =>
        {
            var preview = KeepLaterRestorePreparationTests.Preview();
            var state = new CategoryImportState([], []);
            var plan = KeepLaterRestorePreparation.Build(preview, state, state, "BACKUP", "CURRENT");
            var calls = 0;
            var release = new TaskCompletionSource<string>();
            using var form = new KeepLaterRestorePreparationForm(plan, (UiLanguage)language,
                (_, _, _) => { calls++; return release.Task; });
            form.Show();
            var button = Find<Button>(form, "createRestoreWorkspace");
            Assert.False(button.Enabled);
            Find<ComboBox>(form, "restoreSettingsChoice").SelectedIndex = 1;
            Assert.True(button.Enabled);
            Wait(form.BuildWorkspaceAsync(() => false));
            Assert.Equal(0, calls);
            var work = form.BuildWorkspaceAsync(() => true);
            Wait(form.BuildWorkspaceAsync(() => true));
            Assert.Equal(1, calls);
            Assert.False(button.Enabled);
            release.SetResult(@"C:\synthetic-workspace");
            Wait(work);
            Application.DoEvents();
            Assert.Contains(language == (int)UiLanguage.English ? "Verification completed" : "검증 완료", Find<TextBox>(form, "restoreWorkspaceStatus").Text);
            Assert.False(button.Enabled);
            Save(form, $"restore-workspace-ready-{language}.png");
        });
    }

    [Fact]
    public void ClosingRequestsCancellationAndWaitsForWorker()
    {
        InSta(() =>
        {
            var state = new CategoryImportState([], []);
            var plan = KeepLaterRestorePreparation.Build(KeepLaterRestorePreparationTests.Preview(), state, state, "A", "B", RestoreSettingsChoice.KeepCurrent);
            var release = new TaskCompletionSource<string>();
            CancellationToken token = default;
            using var form = new KeepLaterRestorePreparationForm(plan, UiLanguage.English, (_, t, _) => { token = t; return release.Task; });
            form.Show();
            var work = form.BuildWorkspaceAsync(() => true);
            form.Close();
            Assert.False(form.IsDisposed);
            Assert.True(token.IsCancellationRequested);
            release.SetCanceled(token);
            Wait(work);
            Assert.Contains("Cancelled", Find<TextBox>(form, "restoreWorkspaceStatus").Text);
            form.Close();
            Assert.True(form.IsDisposed);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ChooserLocksFullRestoreWhileCapturingAndKeepsMergeDisabled(int language)
    {
        InSta(() =>
        {
            var release = new TaskCompletionSource();
            var calls = 0;
            var plan = new DataBackupRestorePlan(true, true, 0, null, DataBackupRecordCounts.Empty, null);
            using var form = new RestoreModeChoiceForm((UiLanguage)language, plan, prepareFrozen: _ => { calls++; return release.Task; });
            form.Show();
            var work = form.PrepareFrozenAsync();
            Assert.False(Find<Button>(form, "continueFullRestore").Enabled);
            form.Close();
            Assert.False(form.IsDisposed);
            Wait(form.PrepareFrozenAsync());
            Assert.Equal(1, calls);
            release.SetResult();
            Wait(work);
            Assert.True(Find<Button>(form, "continueFullRestore").Enabled);
            Assert.False(Find<Button>(form, "keepLaterPreview").Enabled);
            Save(form, $"restore-frozen-choice-{language}.png");
        });
    }

    private static T Find<T>(Form form, string name) where T : Control => Assert.IsType<T>(Assert.Single(form.Controls.Find(name, true)));
    private static void Wait(Task task)
    {
        var timer = Stopwatch.StartNew();
        while (!task.IsCompleted && timer.Elapsed < TimeSpan.FromSeconds(10)) { Application.DoEvents(); Thread.Sleep(10); }
        Assert.True(task.IsCompleted);
        task.GetAwaiter().GetResult();
    }
    private static void Save(Form form, string name)
    {
        var folder = Environment.GetEnvironmentVariable("TIMEPILOT_TEST_SCREENSHOTS");
        if (folder is null || !Path.IsPathFullyQualified(folder) || !Directory.Exists(folder)) return;
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
        bitmap.Save(Path.Combine(folder, name));
    }
    private static void InSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }
}
