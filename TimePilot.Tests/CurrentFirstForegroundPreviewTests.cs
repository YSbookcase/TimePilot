using System.Runtime.ExceptionServices;
using Microsoft.Data.Sqlite;
using TimePilot.WinForms;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundPreviewTests
{
    [Theory]
    [InlineData(false, @"C:\sandbox\timepilot.db", false)]
    [InlineData(true, null, false)]
    [InlineData(true, "timepilot.db", false)]
    [InlineData(true, @"C:\other\timepilot.db", false)]
    [InlineData(true, @"c:/sandbox/timepilot.db", true)]
    public void SharedImportRequiresADevelopmentLaunchAndTheExactDatabase(bool development, string? configured, bool expected)
    {
        Assert.Equal(expected, TimePilot.WinForms.Form1.IsSharedDataImportEnabled(development, @"C:\sandbox\timepilot.db", configured));
    }

    [Fact]
    public void FilterPartitionsALargePreviewOnlyOnce()
    {
        const int rowCount = 100_000;
        var rows = Enumerable.Range(0, rowCount).ToArray();
        var visits = 0;
        var preview = new CurrentFirstForegroundPreviewForm.PreviewRows<int>(rows, row =>
        {
            visits++;
            return row % 2 == 0 ? 2 : 0;
        });

        Assert.Same(rows, preview.ForFilter(0));
        var candidates = preview.ForFilter(1);
        var excluded = preview.ForFilter(2);
        Assert.Equal(0, candidates[0]);
        Assert.Equal(1, excluded[0]);
        Assert.Equal(50_000, preview.CandidateCount);
        Assert.Equal(50_000, preview.ExcludedCount);
        Assert.Equal(100_000L, preview.IntervalCount);
        for (var i = 0; i < 10; i++)
        {
            Assert.Same(candidates, preview.ForFilter(1));
            Assert.Same(excluded, preview.ForFilter(2));
        }
        Assert.Equal(rowCount, visits);
    }

    [Fact]
    public void IdlePreviewSeparatesConflictsAndNeverModifiesTheInputs()
    {
        using var f = new CategoryImportFixture();
        var backupApp = f.AddApp(f.Source, "editor", @"C:\backup\editor.exe");
        f.AddApp(f.Target, "editor", @"C:\current\editor.exe");
        f.Execute(f.TargetDb, """
            UPDATE foreground_sessions SET started_at='2026-11-22T09:00:00Z', ended_at='2026-11-22T10:00:00Z', last_observed_at='2026-11-22T10:00:00Z';
            INSERT INTO idle_sessions(started_at, ended_at, threshold_ms) VALUES
                ('2026-11-22T10:00:00Z', '2026-11-22T10:30:00Z', 60000), ('2026-11-22T15:00:00Z', NULL, 60000);
            """);
        f.Execute(f.SourceDb, $"""
            UPDATE foreground_sessions SET started_at='2026-11-22T11:00:00Z', ended_at='2026-11-22T12:00:00Z', last_observed_at='2026-11-22T12:00:00Z';
            INSERT INTO idle_sessions(started_at, ended_at, foreground_app_id, threshold_ms) VALUES
                ('2026-11-22T08:30:00Z', '2026-11-22T09:00:00Z', NULL, 60000),
                ('2026-11-22T09:15:00Z', '2026-11-22T09:30:00Z', NULL, 60000),
                ('2026-11-22T10:15:00Z', '2026-11-22T10:25:00Z', NULL, 60000),
                ('2026-11-22T11:15:00Z', '2026-11-22T11:45:00Z', NULL, 60000),
                ('2026-11-22T12:00:00Z', '2026-11-22T12:15:00Z', NULL, 60000),
                ('2026-11-22T12:10:00Z', '2026-11-22T12:20:00Z', NULL, 60000),
                ('2026-11-22T13:00:00Z', '2026-11-22T13:15:00Z', {backupApp}, 60000),
                ('2026-11-22T14:00:00Z', NULL, NULL, 60000),
                ('2026-11-22T15:15:00Z', '2026-11-22T15:25:00Z', NULL, 60000);
            """);
        f.BuildZip();
        var hashes = new[] { f.Hash(f.Zip), f.Hash(f.TargetDb), f.Hash(f.Settings) };
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings, includeIdle: true);
        var preview = session.Analyze().Preview;
        Assert.False(preview.IdleAnalysisUnavailable);
        Assert.Equal(new[]
        {
            IdleImportDecision.AddWhole, IdleImportDecision.CurrentActivityOverlap, IdleImportDecision.CurrentActivityOverlap,
            IdleImportDecision.BackupForegroundOverlap, IdleImportDecision.BackupIdleOverlap, IdleImportDecision.BackupIdleOverlap,
            IdleImportDecision.UnresolvedApp, IdleImportDecision.UnclosedBackup, IdleImportDecision.CurrentActivityOverlap
        }, preview.IdleRows!.Select(row => row.Decision));
        Assert.Equal(hashes, new[] { f.Hash(f.Zip), f.Hash(f.TargetDb), f.Hash(f.Settings) });

        f.Execute(f.TargetDb, "UPDATE idle_sessions SET started_at='invalid';");
        var refreshed = session.Analyze(refresh: true).Preview;
        Assert.True(refreshed.IdleAnalysisUnavailable);
        Assert.Null(refreshed.IdleRows);
        Assert.Single(refreshed.Rows);
    }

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
        Assert.Equal(pathChanged ? ForegroundAppMatchIssue.DifferentPath : (ForegroundAppMatchIssue?)null, row.AppMatchIssue);
        Assert.Equal(hashes, new[] { f.Hash(f.Zip), f.Hash(f.TargetDb), f.Hash(f.Settings) });
    }

    [Fact]
    public void PreviewDistinguishesZeroLengthFromInvalidTimeAndMissingAppPath()
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "zero", @"C:\zero.exe");
        f.AddApp(f.Source, "invalid", @"C:\invalid.exe");
        f.AddApp(f.Source, "missing-path", @"C:\missing-path.exe");
        f.AddApp(f.Target, "missing-path", null);
        f.Execute(f.TargetDb, "DELETE FROM foreground_sessions;");
        f.Execute(f.SourceDb, """
            UPDATE foreground_sessions
            SET ended_at=started_at, last_observed_at=started_at, duration_ms=0
            WHERE app_id=(SELECT id FROM apps WHERE process_name='zero');
            UPDATE foreground_sessions
            SET ended_at='2026-11-21T00:00:00Z'
            WHERE app_id=(SELECT id FROM apps WHERE process_name='invalid');
            UPDATE foreground_sessions
            SET started_at='2026-11-22T10:00:00Z', ended_at='2026-11-22T11:00:00Z',
                last_observed_at='2026-11-22T11:00:00Z', duration_ms=3600000
            WHERE app_id=(SELECT id FROM apps WHERE process_name='missing-path');
            """);
        f.BuildZip();
        var rows = CurrentFirstForegroundPreview.Analyze(f.Zip, f.TargetDb, f.Settings).Rows.ToDictionary(row => row.App);
        Assert.Equal(ForegroundImportDecision.AddObservation, rows["zero"].WithEdges.Decision);
        var observation = Assert.Single(rows["zero"].WithEdges.Segments);
        Assert.Equal(observation.Start, observation.End);
        Assert.Equal(ForegroundImportDecision.InvalidInterval, rows["invalid"].Default.Decision);
        Assert.Equal(ForegroundImportDecision.UnresolvedApp, rows["missing-path"].Default.Decision);
        Assert.Equal(ForegroundAppMatchIssue.MissingPath, rows["missing-path"].AppMatchIssue);
    }

    [Fact]
    public void MissingBackupEndIsShownAndUnobservedCurrentRowProtectsItsSpan()
    {
        using var f = new CategoryImportFixture();
        var closed = f.AddApp(f.Source, "closed", @"C:\closed.exe");
        var unclosed = f.AddApp(f.Source, "unclosed", @"C:\unclosed.exe");
        f.AddApp(f.Target, "active", @"C:\active.exe");
        f.Execute(f.SourceDb, $"UPDATE foreground_sessions SET started_at='2026-11-22T10:00:00Z', ended_at='2026-11-22T11:00:00Z', last_observed_at='2026-11-22T11:00:00Z' WHERE app_id={closed};");
        f.Execute(f.SourceDb, $"UPDATE foreground_sessions SET ended_at=NULL,last_observed_at=NULL WHERE app_id={unclosed};");
        f.Execute(f.TargetDb, "UPDATE foreground_sessions SET started_at='2026-11-22T09:00:00Z', ended_at=NULL, last_observed_at=NULL;");
        f.BuildZip();
        var rows = CurrentFirstForegroundPreview.Analyze(f.Zip, f.TargetDb, f.Settings).Rows;
        Assert.Equal(ForegroundImportDecision.UnclosedBackup, rows.Single(r => r.App == "unclosed").Default.Decision);
        Assert.Equal(ForegroundImportDecision.UnresolvedCurrentApp, rows.Single(r => r.App == "closed").WithEdges.Decision);
    }

    [Fact]
    public void ImportsInterruptedForegroundThroughLastObservationAndDoesNotReimportPoints()
    {
        using var f = new CategoryImportFixture();
        f.AddApp(f.Source, "observed-once", @"C:\once.exe");
        f.AddApp(f.Source, "observed-longer", @"C:\long.exe");
        f.Execute(f.SourceDb, """
            ALTER TABLE foreground_sessions DROP COLUMN end_unconfirmed;
            UPDATE foreground_sessions SET started_at='2026-11-22T09:00:00Z', last_observed_at='2026-11-22T09:00:00Z',
                ended_at=NULL, duration_ms=NULL WHERE app_id=(SELECT id FROM apps WHERE process_name='observed-once');
            UPDATE foreground_sessions SET started_at='2026-11-22T10:00:00Z', last_observed_at='2026-11-22T10:01:00Z',
                ended_at=NULL, duration_ms=NULL WHERE app_id=(SELECT id FROM apps WHERE process_name='observed-longer');
            """);
        f.Execute(f.TargetDb, "ALTER TABLE foreground_sessions DROP COLUMN end_unconfirmed;");
        f.BuildZip();
        var zipHash = f.Hash(f.Zip);
        using var session = new CurrentFirstForegroundPreviewSession(f.Zip, f.TargetDb, f.Settings);
        var approved = session.Analyze();
        Assert.All(approved.Preview.Rows, row => Assert.True(row.EndUnconfirmed));
        Assert.Equal(new[] { ForegroundImportDecision.AddObservation, ForegroundImportDecision.AddWhole },
            approved.Preview.Rows.Select(row => row.Default.Decision));
        Assert.Equal(new(false, 2), CurrentFirstForegroundLiveImport.Apply(approved.Capture.BackupSnapshot, f.TargetDb, approved.Preview,
            ForegroundOverlapPolicy.SkipOverlaps));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM foreground_sessions WHERE end_unconfirmed=1 AND started_at=ended_at AND duration_ms=0;"));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM foreground_sessions WHERE end_unconfirmed=1 AND ended_at=last_observed_at AND duration_ms=60000;"));
        Assert.Equal(60000, Assert.Single(f.Target.GetForegroundUsageForPeriod(f.Now, f.Now.AddDays(1))).ActiveUsageMs);
        Assert.Empty(session.Analyze(refresh: true).Preview.Rows.SelectMany(row => row.Default.Segments));
        Assert.Equal(zipHash, f.Hash(f.Zip));
    }

    [Fact]
    public void StartupClosesInterruptedForegroundAtLastObservationAndLeavesInvalidRowUnchanged()
    {
        using var f = new CategoryImportFixture();
        var app = f.AddApp(f.Target, "editor", @"C:\editor.exe");
        f.Execute(f.TargetDb, $"""
            DELETE FROM foreground_sessions;
            ALTER TABLE foreground_sessions DROP COLUMN end_unconfirmed;
            INSERT INTO foreground_sessions(app_id,started_at,last_observed_at) VALUES
              ({app},'2026-11-22T08:00:00Z','2026-11-22T08:00:00Z'),
              ({app},'2026-11-22T09:00:00Z','2026-11-22T09:02:00Z'),
              ({app},'2026-11-22T11:00:00Z','2026-11-22T10:00:00Z');
            """);
        f.Target.Initialize(f.Now.AddDays(1), f.Now);
        f.Target.Initialize(f.Now.AddDays(2), f.Now);
        Assert.Equal(2L, f.Scalar("SELECT count(*) FROM foreground_sessions WHERE ended_at=last_observed_at AND end_unconfirmed=1;"));
        Assert.Equal(120000L, f.Scalar("SELECT sum(duration_ms) FROM foreground_sessions WHERE end_unconfirmed=1;"));
        Assert.Equal(1L, f.Scalar("SELECT count(*) FROM foreground_sessions WHERE ended_at IS NULL AND end_unconfirmed=0;"));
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
                var scopedOpens = 0;
                using (var chooser = new RestoreModeChoiceForm(english ? UiLanguage.English : (UiLanguage)0, backupPlan,
                    allowKeepLater: true, previewCurrentImport: owner =>
                    {
                        opens++;
                        Assert.False(Find<Button>((Form)owner, "previewCurrentImport").Enabled);
                        return Task.FromResult(RestoreAttemptOutcome.ReturnToModes);
                    }))
                {
                    chooser.Show();
                    Assert.True(Find<Button>(chooser, "previewCurrentImport").Visible);
                    Assert.False(Find<RadioButton>(chooser, "restoreModeCurrentImport").Enabled);
                    Assert.False(Find<Button>(chooser, "previewCurrentImportForPeriod").Visible);
                    chooser.PreviewCurrentImportAsync().GetAwaiter().GetResult();
                    Assert.Equal(1, opens);
                    Assert.False(Find<Button>(chooser, "continueFullRestore").Enabled);
                    Assert.False(Find<RadioButton>(chooser, "restoreModeCurrentImport").Enabled);
                    Assert.Equal(RestoreModeChoice.Cancel, chooser.Choice);
                }
                using (var chooser = new RestoreModeChoiceForm(english ? UiLanguage.English : UiLanguage.Korean, backupPlan,
                    allowKeepLater: true, allowCurrentImport: true, previewCurrentImport: async owner =>
                    {
                        var dialog = Assert.IsType<RestoreModeChoiceForm>(owner);
                        Assert.False(Find<Button>(dialog, "continueFullRestore").Enabled);
                        Assert.False(Find<RadioButton>(dialog, "restoreModeFullReplace").Enabled);
                        opens++;
                        await dialog.ContinueSelectedModeAsync();
                        return RestoreAttemptOutcome.ReturnToModes;
                    }, previewCurrentImportForPeriod: owner =>
                    {
                        scopedOpens++;
                        Assert.False(Find<Button>(owner, "previewCurrentImportForPeriod").Enabled);
                        return Task.FromResult(RestoreAttemptOutcome.ReturnToModes);
                    }))
                {
                    chooser.Show();
                    Assert.Empty(chooser.Controls.Find("previewCurrentImport", true));
                    var mode = Find<RadioButton>(chooser, "restoreModeCurrentImport");
                    Assert.True(mode.Enabled);
                    var next = Find<Button>(chooser, "continueFullRestore");
                    Assert.False(next.Enabled);
                    mode.Checked = true;
                    Assert.Equal(english ? "Open import preview" : "가져오기 미리보기", next.Text);
                    Assert.True(next.Enabled);
                    var periodPreview = Find<Button>(chooser, "previewCurrentImportForPeriod");
                    Assert.True(periodPreview.Visible);
                    periodPreview.PerformClick();
                    Assert.Equal(1, scopedOpens);
                    Assert.Equal(1, opens);
                    Assert.True(periodPreview.Enabled);
                    next.PerformClick();
                    Assert.Equal(2, opens);
                    Assert.Equal(DialogResult.None, chooser.DialogResult);
                    Assert.Equal(RestoreModeChoice.Cancel, chooser.Choice);
                    Assert.True(mode.Checked && next.Enabled);
                    Find<RadioButton>(chooser, "restoreModeFullReplace").Checked = true;
                    Assert.False(periodPreview.Visible);
                    next.PerformClick();
                    Assert.Equal(2, opens);
                    Assert.Equal(DialogResult.OK, chooser.DialogResult);
                    Assert.Equal(RestoreModeChoice.FullReplace, chooser.Choice);
                }
                using (var chooser = new RestoreModeChoiceForm(english ? UiLanguage.English : UiLanguage.Korean, backupPlan,
                    allowKeepLater: true, allowCurrentImport: true, previewCurrentImport: _ => Task.FromResult(RestoreAttemptOutcome.Finished)))
                {
                    chooser.Show();
                    Find<RadioButton>(chooser, "restoreModeCurrentImport").Checked = true;
                    chooser.ContinueSelectedModeAsync().GetAwaiter().GetResult();
                    Assert.Equal(RestoreModeChoice.CurrentImport, chooser.Choice);
                    Assert.Equal(DialogResult.OK, chooser.DialogResult);
                }
                var start = DateTimeOffset.UnixEpoch;
                var previewCalls = 0;
                using (var readOnlyChooser = new RestoreModeChoiceForm(english ? UiLanguage.English : UiLanguage.Korean, backupPlan,
                    allowKeepLater: true, previewCurrentImport: _ => Task.FromResult(RestoreAttemptOutcome.Finished),
                    previewCurrentImportForPeriod: _ =>
                    {
                        previewCalls++;
                        return Task.FromResult(RestoreAttemptOutcome.Finished);
                    }))
                {
                    readOnlyChooser.Show();
                    var mode = Find<RadioButton>(readOnlyChooser, "restoreModeCurrentImport");
                    Assert.True(mode.Enabled);
                    mode.Checked = true;
                    var periodButton = Find<Button>(readOnlyChooser, "previewCurrentImportForPeriod");
                    Assert.True(periodButton.Visible && periodButton.Enabled);
                    periodButton.PerformClick();
                    Assert.Equal(1, previewCalls);
                    Assert.Equal(DialogResult.None, readOnlyChooser.DialogResult);
                    readOnlyChooser.ContinueSelectedModeAsync().GetAwaiter().GetResult();
                    Assert.Equal(DialogResult.None, readOnlyChooser.DialogResult);
                    Assert.Equal(RestoreModeChoice.Cancel, readOnlyChooser.Choice);
                }
                var fullPreview = new CurrentFirstForegroundPreview([])
                {
                    Binding = new ForegroundSnapshotBinding("backup", "current", start),
                    IdleRows = [],
                    ProcessRows = [],
                    Recorder = new RecorderPreview([], 0)
                };
                using (var readOnlyPreview = new CurrentFirstForegroundPreviewForm(fullPreview, english,
                    reanalyze: _ => Task.FromResult(fullPreview), allowFullPreview: true))
                {
                    readOnlyPreview.Show();
                    Assert.Equal(4, Find<ComboBox>(readOnlyPreview, "importRecordType").Items.Count);
                    Assert.True(Find<Button>(readOnlyPreview, "chooseImportPeriod").Visible);
                    Assert.Empty(readOnlyPreview.Controls.Find("applyForegroundImport", true));
                    Assert.Empty(readOnlyPreview.Controls.Find("createForegroundImportTestDb", true));
                }
                using (var sharedApply = new CurrentFirstForegroundPreviewForm(fullPreview, english,
                    viewState: new(false, 0, CreateSafetyBackup: false), applyDatabase: @"C:\sandbox\timepilot.db",
                    safetyBackupDirectory: @"C:\sandbox\backups", requireSafetyBackup: true))
                {
                    sharedApply.Show();
                    var required = Find<CheckBox>(sharedApply, "createPreImportSafetyBackup");
                    Assert.True(required.Checked);
                    Assert.False(required.Enabled);
                    Assert.True(sharedApply.ViewState.CreateSafetyBackup);
                }
                var row = new ForegroundPreviewRow("editor", start, start.AddHours(1),
                    new(1, ForegroundImportDecision.SameAppOverlapSkipped, []),
                    new(1, ForegroundImportDecision.AddEdges, [new(start, start.AddMinutes(15))]));
                using var form = new CurrentFirstForegroundPreviewForm(new([row]), english);
                form.Show();
                var grid = Find<DataGridView>(form, "foregroundImportGrid");
                var edges = Find<CheckBox>(form, "includeSameAppEdges");
                Assert.True(grid.ReadOnly);
                Assert.False(edges.Checked);
                Assert.Contains(english ? "option is off" : "옵션 꺼짐", Assert.IsType<string>(grid.Rows[0].Cells[2].Value));
                Assert.Equal("", grid.Rows[0].Cells[3].Value);
                Find<ComboBox>(form, "foregroundImportFilter").SelectedIndex = 1;
                Assert.Equal(0, grid.RowCount);
                edges.Checked = true;
                Assert.Equal(1, grid.RowCount);
                Assert.Contains(english ? "before or after" : "겹치기 전·후", Assert.IsType<string>(grid.Rows[0].Cells[2].Value));
                Assert.NotEmpty(Assert.IsType<string>(grid.Rows[0].Cells[3].Value));
                using (var equalCounts = new CurrentFirstForegroundPreviewForm(new([row, row with
                {
                    App = "other",
                    WithEdges = row.Default
                }]), english))
                {
                    equalCounts.Show();
                    Find<CheckBox>(equalCounts, "includeSameAppEdges").Checked = true;
                    var equalFilter = Find<ComboBox>(equalCounts, "foregroundImportFilter");
                    var equalGrid = Find<DataGridView>(equalCounts, "foregroundImportGrid");
                    equalFilter.SelectedIndex = 1;
                    Assert.Equal(1, equalGrid.RowCount);
                    Assert.Equal("editor", equalGrid.Rows[0].Cells[0].Value);
                    equalFilter.SelectedIndex = 2;
                    Assert.Equal(1, equalGrid.RowCount);
                    Assert.Equal("other", equalGrid.Rows[0].Cells[0].Value);
                }
                var pageSize = CurrentFirstForegroundPreviewForm.PageSize;
                using (var paged = new CurrentFirstForegroundPreviewForm(new CurrentFirstForegroundPreview([])
                {
                    ProcessRows = Enumerable.Range(1, pageSize * 2 + 25).Select(pid => new ProcessPreviewRow(start, start,
                        "editor", pid, pid % 2 == 0 ? ProcessImportDecision.AddWhole : ProcessImportDecision.Invalid)).ToArray()
                }, english, applyDatabase: @"C:\RestoreSandbox\timepilot.db"))
                {
                    paged.Show();
                    Find<ComboBox>(paged, "importRecordType").SelectedIndex = 1;
                    var process = Find<DataGridView>(paged, "processImportGrid");
                    var nextPage = Find<Button>(paged, "nextImportPage");
                    var previousPage = Find<Button>(paged, "previousImportPage");
                    Assert.Equal(pageSize, process.RowCount);
                    nextPage.PerformClick();
                    Assert.Equal($"editor (PID {pageSize + 1})", process.Rows[0].Cells[0].Value);
                    nextPage.PerformClick();
                    Assert.Equal(25, process.RowCount);
                    Assert.False(nextPage.Enabled);
                    var pageFilter = Find<ComboBox>(paged, "foregroundImportFilter");
                    pageFilter.SelectedIndex = 1;
                    Assert.False(previousPage.Enabled);
                    Assert.Equal(pageSize, process.RowCount);
                    Assert.Equal("editor (PID 2)", process.Rows[0].Cells[0].Value);
                    nextPage.PerformClick();
                    Assert.Equal(12, process.RowCount);
                    Assert.True(Find<Button>(paged, "applyForegroundImport").Enabled);
                    pageFilter.SelectedIndex = 2;
                    Assert.Equal("editor (PID 1)", process.Rows[0].Cells[0].Value);
                    Assert.True(Find<Button>(paged, "applyForegroundImport").Enabled);
                }
                Assert.Equal("closeForegroundImportPreview", Assert.IsType<Button>(form.AcceptButton).Name);
                Assert.Empty(form.Controls.Find("createForegroundImportTestDb", true));
                Assert.Empty(form.Controls.Find("applyForegroundImport", true));
                using var reopened = new CurrentFirstForegroundPreviewForm(new([row]), english, viewState: form.ViewState,
                    reanalyze: _ => Task.FromResult(new CurrentFirstForegroundPreview([row])));
                reopened.Show();
                Assert.True(Find<CheckBox>(reopened, "includeSameAppEdges").Checked);
                Assert.Equal(1, Find<ComboBox>(reopened, "foregroundImportFilter").SelectedIndex);
                Assert.Equal(DialogResult.None, Find<Button>(reopened, "refreshForegroundImportPreview").DialogResult);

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

                using var sandbox = new CurrentFirstForegroundPreviewForm(new CurrentFirstForegroundPreview([row])
                {
                    IdleRows = [new(start, start.AddHours(1), "-", IdleImportDecision.AddWhole)],
                    ProcessRows = [new(start, start.AddHours(1), "editor", 42, ProcessImportDecision.AddWhole)],
                    Recorder = new([new(start, start.AddHours(1), RecorderImportDecision.BackupOverlap, 1, null, [])], 1)
                }, english, applyDatabase: @"C:\RestoreSandbox\timepilot.db",
                    safetyBackupDirectory: @"C:\RestoreSandbox\backups\before-import");
                sandbox.Show();
                var apply = Find<Button>(sandbox, "applyForegroundImport");
                Assert.True(apply.Enabled);
                var safetyBackup = Find<CheckBox>(sandbox, "createPreImportSafetyBackup");
                Assert.True(safetyBackup.Checked);
                safetyBackup.Checked = false;
                Assert.False(sandbox.ViewState.CreateSafetyBackup);
                Find<CheckBox>(sandbox, "includeSameAppEdges").Checked = true;
                Assert.True(apply.Enabled);
                Assert.Equal(ForegroundOverlapPolicy.KeepSameAppEdges, sandbox.Policy);
                Assert.NotSame(apply, sandbox.AcceptButton);
                var recordType = Find<ComboBox>(sandbox, "importRecordType");
                recordType.SelectedIndex = 1;
                Assert.True(apply.Enabled);
                Assert.True(sandbox.ViewState.ShowIdle);
                var idleGrid = Find<DataGridView>(sandbox, "idleImportGrid");
                Assert.True(idleGrid.Visible);
                Assert.Equal(1, idleGrid.RowCount);
                recordType.SelectedIndex = 2;
                Assert.True(sandbox.ViewState.ShowProcess);
                var processGrid = Find<DataGridView>(sandbox, "processImportGrid");
                Assert.False(idleGrid.Visible);
                Assert.Single(processGrid.Rows);
                Assert.Contains("PID 42", Assert.IsType<string>(processGrid.Rows[0].Cells[0].Value));
                recordType.SelectedIndex = 3;
                Assert.True(sandbox.ViewState.ShowRecorder);
                var recorderGrid = Find<DataGridView>(sandbox, "recorderImportGrid");
                Assert.Single(recorderGrid.Rows);
                Assert.Contains(english ? "another backup" : "백업 앱 실행 기록끼리", Assert.IsType<string>(recorderGrid.Rows[0].Cells[2].Value));
                recordType.SelectedIndex = 1;
                Assert.Same(idleGrid, Find<DataGridView>(sandbox, "idleImportGrid"));
                Assert.True(idleGrid.Visible);
                Assert.False(recorderGrid.Visible);
                recordType.SelectedIndex = 0;
                Assert.True(apply.Enabled);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreviewReanalysisPreservesSafetyBackupPolicy(bool requireSafetyBackup)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var day = new DateTime(2026, 11, 22);
                var period = BackupImportPeriod.FromDates(day, day, TimeZoneInfo.Utc);
                var start = period.Start;
                var candidate = new ForegroundImportRow(1, ForegroundImportDecision.AddWhole, [new(start, start.AddHours(1))]);
                var row = new ForegroundPreviewRow("original", start, start.AddHours(1), candidate, candidate);
                var preview = new CurrentFirstForegroundPreview([row]) { Binding = new("backup", "current", period.EndExclusive, period) };
                var updated = preview with
                {
                    Rows = [row with { App = "updated" }],
                    Binding = preview.Binding! with { Period = null }
                };
                var pending = new TaskCompletionSource<CurrentFirstForegroundPreview>(TaskCreationOptions.RunContinuationsAsynchronously);
                var calls = 0;
                using var form = new CurrentFirstForegroundPreviewForm(preview, en: true,
                    viewState: new(false, 0, CreateSafetyBackup: false),
                    reanalyze: requested =>
                    {
                        Assert.Null(requested);
                        return ++calls == 1 ? pending.Task : Task.FromException<CurrentFirstForegroundPreview>(new IOException("analysis failed"));
                    }, applyDatabase: @"C:\RestoreSandbox\timepilot.db",
                    safetyBackupDirectory: @"C:\RestoreSandbox\backups", requireSafetyBackup: requireSafetyBackup);
                form.Show();
                var handle = form.Handle;
                var filter = Find<ComboBox>(form, "foregroundImportFilter");
                filter.SelectedIndex = 1;
                var apply = Find<Button>(form, "applyForegroundImport");
                var progress = Find<ProgressBar>(form, "importAnalysisProgress");
                var status = Find<Label>(form, "importAnalysisStatus");
                var safetyBackup = Find<CheckBox>(form, "createPreImportSafetyBackup");
                void AssertBackupPolicy()
                {
                    Assert.Equal(requireSafetyBackup, safetyBackup.Checked);
                    Assert.Equal(!requireSafetyBackup, safetyBackup.Enabled);
                    Assert.Equal(requireSafetyBackup, form.ViewState.CreateSafetyBackup);
                }
                AssertBackupPolicy();
                Find<Button>(form, "clearImportPeriod").PerformClick();
                Assert.True(form.Visible && progress.Visible);
                Assert.Equal(ProgressBarStyle.Marquee, progress.Style);
                Assert.Contains("Analyzing", status.Text);
                Assert.False(apply.Enabled || filter.Enabled);
                Assert.False(safetyBackup.Enabled);
                Assert.Equal("original", Find<DataGridView>(form, "foregroundImportGrid").Rows[0].Cells[0].Value);
                form.Close();
                Assert.True(form.Visible);

                pending.SetResult(updated);
                Assert.True(SpinWait.SpinUntil(() => { Application.DoEvents(); return !progress.Visible; }, TimeSpan.FromSeconds(5)));
                Assert.True(form.Visible && apply.Enabled && filter.Enabled);
                Assert.Equal(handle, form.Handle);
                Assert.Equal("Analysis complete.", status.Text);
                Assert.Equal(1, filter.SelectedIndex);
                Assert.Equal("updated", Find<DataGridView>(form, "foregroundImportGrid").Rows[0].Cells[0].Value);
                Assert.False(Find<Button>(form, "clearImportPeriod").Visible);
                AssertBackupPolicy();

                Find<Button>(form, "refreshForegroundImportPreview").PerformClick();
                Assert.Equal(2, calls);
                Assert.Contains("previous results", status.Text);
                Assert.False(progress.Visible);
                Assert.True(form.Visible && apply.Enabled);
                AssertBackupPolicy();
                Assert.Equal("updated", Find<DataGridView>(form, "foregroundImportGrid").Rows[0].Cells[0].Value);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static T Find<T>(Form form, string name) where T : Control => Assert.IsType<T>(Assert.Single(form.Controls.Find(name, true)));
}
