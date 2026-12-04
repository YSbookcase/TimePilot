using System.Runtime.ExceptionServices;
using Microsoft.Data.Sqlite;
using TimePilot.WinForms;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundPreviewTests
{
    [Fact]
    public void ReopenReusesEvidenceAndExplicitRefreshReplacesItOnlyOnSuccess()
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "editor", @"C:\editor.exe");
        f.Execute(f.SourceDb, "UPDATE foreground_sessions SET started_at='2026-11-22T10:00:00Z', ended_at='2026-11-22T11:00:00Z', last_observed_at='2026-11-22T11:00:00Z', duration_ms=3600000;");
        f.BuildZip();
        string finalRoot;
        using (var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings))
        {
            var first = session.Analyze();
            Assert.Equal(ForegroundImportDecision.AddWhole, Assert.Single(first.Preview.Rows).Default.Decision);
            var oldRoot = first.Capture.LiveWorkingDirectory;
            f.AddApp(f.Target, "browser", @"C:\browser.exe");
            f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T10:15:00Z', ended_at='2026-11-22T10:45:00Z', last_observed_at='2026-11-22T10:45:00Z';");
            SqliteConnection.ClearAllPools();
            Assert.Same(first, session.Analyze());
            Assert.True(Directory.Exists(oldRoot));

            var refreshed = session.Analyze(refresh: true);
            Assert.NotSame(first, refreshed);
            Assert.Equal(ForegroundImportDecision.DifferentAppOverlap, Assert.Single(refreshed.Preview.Rows).Default.Decision);
            Assert.False(Directory.Exists(oldRoot));
            finalRoot = refreshed.Capture.LiveWorkingDirectory;
            File.Delete(f.Zip);
            Assert.Throws<FileNotFoundException>(() => session.Analyze(refresh: true));
            Assert.Same(refreshed, session.Analyze());
            Assert.True(Directory.Exists(finalRoot));
        }
        Assert.False(Directory.Exists(finalRoot));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZipPreviewUsesFrozenInputsAndRecognizesOnlyConfirmedPaths(bool pathChanged)
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "editor", @"C:\editor.exe");
        f.AddApp(f.Target, "editor", pathChanged ? @"D:\editor.exe" : @"C:\editor.exe");
        f.Execute(f.SourceDb, "UPDATE foreground_sessions SET started_at='2026-11-22T10:00:00Z', ended_at='2026-11-22T11:00:00Z', last_observed_at='2026-11-22T11:00:00Z', duration_ms=3600000;");
        f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T10:15:00Z', ended_at='2026-11-22T10:45:00Z', last_observed_at='2026-11-22T10:45:00Z';");
        f.BuildZip();
        var hashes = new[] { f.Hash(f.Zip), f.Hash(f.TargetDb), f.Hash(f.Settings) };
        var row = Assert.Single(CurrentFirstForegroundPreview.Analyze(f.Zip, f.TargetDb, f.Settings).Rows);
        Assert.Equal("editor", row.App);
        Assert.Equal(pathChanged ? ForegroundImportDecision.UnresolvedApp : ForegroundImportDecision.SameAppOverlapSkipped, row.Default.Decision);
        Assert.Equal(pathChanged ? ForegroundImportDecision.UnresolvedApp : ForegroundImportDecision.AddEdges, row.WithEdges.Decision);
        Assert.Equal(pathChanged ? 0 : 2, row.WithEdges.Segments.Count);
        Assert.Equal(hashes, new[] { f.Hash(f.Zip), f.Hash(f.TargetDb), f.Hash(f.Settings) });
    }

    [Fact]
    public void MissingBackupEndIsShownAndUnobservedCurrentRowProtectsItsSpan()
    {
        using var f = new CategoryImportFixture();
        var closed = f.AddApp(f.Source, "closed", @"C:\closed.exe");
        var unclosed = f.AddApp(f.Source, "unclosed", @"C:\unclosed.exe");
        f.AddApp(f.Target, "active", @"C:\active.exe");
        f.Execute(f.SourceDb, $"UPDATE foreground_sessions SET started_at='2026-11-22T10:00:00Z', ended_at='2026-11-22T11:00:00Z', last_observed_at='2026-11-22T11:00:00Z' WHERE app_id={closed};");
        f.Execute(f.SourceDb, $"UPDATE foreground_sessions SET ended_at=NULL WHERE app_id={unclosed};");
        f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T09:00:00Z', ended_at=NULL, last_observed_at=NULL;");
        f.BuildZip();
        var rows = CurrentFirstForegroundPreview.Analyze(f.Zip, f.TargetDb, f.Settings).Rows;
        Assert.Equal(ForegroundImportDecision.UnclosedBackup, rows.Single(r => r.App == "unclosed").Default.Decision);
        Assert.Equal(ForegroundImportDecision.UnresolvedCurrentApp, rows.Single(r => r.App == "closed").WithEdges.Decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreviewOptionChangesRowsAndHasNoApplyButton(bool english)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var backupPlan = new DataBackupRestorePlan(true, true, 0, null, DataBackupRecordCounts.Empty, null);
                var opens = 0;
                using (var chooser = new RestoreModeChoiceForm(english ? UiLanguage.English : (UiLanguage)0, backupPlan,
                    allowKeepLater: true, previewCurrentImport: owner =>
                    {
                        opens++;
                        Assert.False(Find<Button>((Form)owner, "previewCurrentImport").Enabled);
                        return Task.CompletedTask;
                    }))
                {
                    chooser.Show();
                    Assert.True(Find<Button>(chooser, "previewCurrentImport").Visible);
                    chooser.PreviewCurrentImportAsync().GetAwaiter().GetResult();
                    Assert.Equal(1, opens);
                    Assert.False(Find<Button>(chooser, "continueFullRestore").Enabled);
                    Assert.Equal(RestoreModeChoice.Cancel, chooser.Choice);
                }
                var start = DateTimeOffset.UnixEpoch;
                var row = new ForegroundPreviewRow("editor", start, start.AddHours(1),
                    new(1, ForegroundImportDecision.SameAppOverlapSkipped, []),
                    new(1, ForegroundImportDecision.AddEdges, [new(start, start.AddMinutes(15))]));
                using var form = new CurrentFirstForegroundPreviewForm(new([row]), english);
                form.Show();
                var grid = Find<DataGridView>(form, "foregroundImportGrid");
                var edges = Find<CheckBox>(form, "includeSameAppEdges");
                Assert.True(grid.ReadOnly);
                Assert.False(edges.Checked);
                Find<ComboBox>(form, "foregroundImportFilter").SelectedIndex = 1;
                Assert.Equal(0, grid.RowCount);
                edges.Checked = true;
                Assert.Equal(1, grid.RowCount);
                Assert.Contains(english ? "edges" : "앞뒤", Assert.IsType<string>(grid.Rows[0].Cells[2].Value));
                Assert.Equal("closeForegroundImportPreview", Assert.IsType<Button>(form.AcceptButton).Name);
                Assert.Empty(form.Controls.Find("createForegroundImportTestDb", true));
                using var reopened = new CurrentFirstForegroundPreviewForm(new([row]), english, viewState: form.ViewState, allowRefresh: true);
                reopened.Show();
                Assert.True(Find<CheckBox>(reopened, "includeSameAppEdges").Checked);
                Assert.Equal(1, Find<ComboBox>(reopened, "foregroundImportFilter").SelectedIndex);
                Assert.Equal(DialogResult.Retry, Find<Button>(reopened, "refreshForegroundImportPreview").DialogResult);

                var buildCalls = 0;
                using var testForm = new CurrentFirstForegroundPreviewForm(new([row]), english, (policy, folder) =>
                {
                    buildCalls++;
                    Assert.Equal(ForegroundOverlapPolicy.KeepSameAppEdges, policy);
                    return Task.FromResult(new ForegroundImportTestOutput(folder,
                        new(Path.Combine(folder, "timepilot.db"), "test", [new(1, 2)])));
                });
                testForm.Show();
                var create = Find<Button>(testForm, "createForegroundImportTestDb");
                Assert.False(create.Enabled);
                Find<CheckBox>(testForm, "includeSameAppEdges").Checked = true;
                Assert.True(create.Enabled);
                testForm.CreateResultAsync(() => throw new InvalidOperationException("Do not select a folder after cancellation."), _ => false).GetAwaiter().GetResult();
                testForm.CreateResultAsync(() => null, count => count == 1).GetAwaiter().GetResult();
                Assert.Equal(0, buildCalls);
                testForm.CreateResultAsync(() => Path.GetTempPath(), count => count == 1).GetAwaiter().GetResult();
                Assert.Equal(1, buildCalls);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static T Find<T>(Form form, string name) where T : Control => Assert.IsType<T>(Assert.Single(form.Controls.Find(name, true)));
}
