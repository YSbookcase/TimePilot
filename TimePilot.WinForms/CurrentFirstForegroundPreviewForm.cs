using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

internal sealed record ForegroundPreviewViewState(bool IncludeEdges, int FilterIndex, bool ShowIdle = false, bool ShowProcess = false,
    bool ShowRecorder = false, bool CreateSafetyBackup = true);

internal sealed class CurrentFirstForegroundPreviewForm : Form
{
    internal const int PageSize = 500;
    private readonly Func<ForegroundOverlapPolicy, string, Task<ForegroundImportTestOutput>>? build;
    private readonly bool en;
    private readonly bool requireSafetyBackup;
    private readonly Button create = new() { Name = "createForegroundImportTestDb", AutoSize = true };
    private readonly Button apply = new() { Name = "applyForegroundImport", AutoSize = true };
    private readonly CheckBox edges;
    private readonly CheckBox safetyBackup = new() { Name = "createPreImportSafetyBackup", AutoSize = true };
    private readonly ComboBox filter;
    private readonly ComboBox recordType;
    private readonly Button close;
    private readonly Button refresh = new() { Name = "refreshForegroundImportPreview", AutoSize = true };
    private readonly Button previousPage = new() { Name = "previousImportPage", AutoSize = true };
    private readonly Button nextPage = new() { Name = "nextImportPage", AutoSize = true };
    private readonly Button choosePeriod = new() { Name = "chooseImportPeriod", AutoSize = true };
    private readonly Button clearPeriod = new() { Name = "clearImportPeriod", AutoSize = true };
    private bool building;
    private bool analyzing;
    private long segments;
    private bool applyBlocked;
    private int idleCount;
    private int processCount;
    private int recorderCount;
    private int eventCount;
    private long TotalIntervals => segments + idleCount + processCount + recorderCount;
    private readonly int idleView;
    private readonly int processView;
    private readonly int recorderView;
    internal ForegroundPreviewViewState ViewState => new(edges.Checked, filter.SelectedIndex,
        recordType.SelectedIndex == idleView, recordType.SelectedIndex == processView, recordType.SelectedIndex == recorderView,
        safetyBackup.Checked);
    internal ForegroundOverlapPolicy Policy => edges.Checked ? ForegroundOverlapPolicy.KeepSameAppEdges : ForegroundOverlapPolicy.SkipOverlaps;

    internal CurrentFirstForegroundPreviewForm(CurrentFirstForegroundPreview preview, bool en,
        Func<ForegroundOverlapPolicy, string, Task<ForegroundImportTestOutput>>? build = null,
        ForegroundPreviewViewState? viewState = null, Func<BackupImportPeriod?, Task<CurrentFirstForegroundPreview>>? reanalyze = null, string? applyDatabase = null,
        string? safetyBackupDirectory = null, bool allowFullPreview = false, bool requireSafetyBackup = false)
    {
        this.en = en;
        this.build = build;
        this.requireSafetyBackup = requireSafetyBackup;
        if (requireSafetyBackup && (applyDatabase is null || string.IsNullOrWhiteSpace(safetyBackupDirectory)))
            throw new ArgumentException("Shared data import requires a safety backup destination.", nameof(safetyBackupDirectory));
        Text = en ? "Backup record import preview" : "백업 기록 가져오기 미리보기";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(950, 570);
        MinimumSize = new Size(780, 440);
        ShowInTaskbar = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 8 };
        layout.RowStyles.Add(new(SizeType.Absolute, allowFullPreview || applyDatabase is not null ? 72 : preview.Binding is null ? 38 : 54));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Absolute, 30));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        string BuildNotice()
        {
            var notice = applyBlocked
                ? (en ? "Some records could not be verified. Import is unavailable until all record types can be checked."
                    : "일부 기록을 분석하지 못했습니다. 모든 기록 유형을 검증하기 전에는 적용할 수 없습니다.")
                : applyDatabase is not null
                ? (en ? "Only missing records are added. Current records and settings are kept."
                    : "빠진 기록만 추가합니다. 현재 기록과 설정은 유지됩니다.") : allowFullPreview
                ? (en ? "Read-only preview. Current records and settings are unchanged."
                    : "읽기 전용 미리보기입니다. 현재 기록과 설정은 변경하지 않습니다.") : build is not null
                ? (en ? "Foreground app records only. You can create a separate test database. The running database is not replaced."
                    : "전경 앱 기록만 분석합니다. 별도 검증용 DB를 만들 수 있으며, 현재 사용 중인 DB는 교체하지 않습니다.") : en
                ? "Foreground app records only. Current records and settings are unchanged. Nothing is imported here."
                : "전경 앱 기록만 분석합니다. 현재 기록과 설정은 바뀌지 않으며, 이 화면에서 실제로 가져오지는 않습니다.";
            if (preview.Binding is { } binding)
                notice += "\r\n" + (en ? $"Analysis as of {Format(binding.ObservedAt)}." : $"분석 기준 시각: {Format(binding.ObservedAt)}");
            return notice;
        }
        var noticeLabel = new Label { Dock = DockStyle.Fill };
        layout.Controls.Add(noticeLabel, 0, 0);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        edges = new CheckBox { Name = "includeSameAppEdges", AutoSize = true, Text = en
            ? "Also add time outside same-app overlaps" : "같은 앱과 겹치기 전·후도 추가",
            Margin = new Padding(3, 6, 14, 3), Checked = viewState?.IncludeEdges ?? false };
        var edgeHelp = new ToolTip();
        edgeHelp.SetToolTip(edges, en
            ? "Foreground only. Backup 10:00–11:00, same app already recorded 10:15–10:45: add only 10:00–10:15 and 10:45–11:00. Existing records stay unchanged."
            : "전경 앱 기록에만 적용합니다. 백업 10:00~11:00 중 현재 같은 앱이 10:15~10:45에 기록됐다면, 10:00~10:15와 10:45~11:00만 추가합니다.");
        Disposed += (_, _) => edgeHelp.Dispose();
        filter = new ComboBox { Name = "foregroundImportFilter", DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        filter.Items.AddRange(en ? ["All", "Candidates", "Excluded"] : ["전체", "후보", "제외"]);
        recordType = new ComboBox { Name = "importRecordType", DropDownStyle = ComboBoxStyle.DropDownList, Width = 185 };
        recordType.Items.Add(en ? "Foreground apps" : "전경 앱 기록");
        idleView = preview.IdleRows is not null || preview.IdleAnalysisUnavailable
            ? recordType.Items.Add(en ? "Idle time" : "유휴 기록") : -1;
        processView = preview.ProcessRows is not null || preview.ProcessAnalysisUnavailable
            ? recordType.Items.Add(en ? "Process runtime" : "프로세스 실행 기록") : -1;
        recorderView = preview.Recorder is not null || preview.RecorderAnalysisUnavailable
            ? recordType.Items.Add(en ? "Recorder / Windows events" : "앱 실행 / Windows 이벤트") : -1;
        recordType.SelectedIndex = recorderView >= 0 && viewState?.ShowRecorder == true ? recorderView
            : processView >= 0 && viewState?.ShowProcess == true ? processView
            : idleView >= 0 && viewState?.ShowIdle == true ? idleView : 0;
        if (recordType.Items.Count > 1) controls.Controls.Add(recordType);
        bool ShowIdle() => recordType.SelectedIndex == idleView;
        bool ShowProcess() => recordType.SelectedIndex == processView;
        bool ShowRecorder() => recordType.SelectedIndex == recorderView;
        controls.Controls.Add(edges);
        controls.Controls.Add(filter);
        static string FormatDates(BackupImportPeriod period) => $"{period.StartDate:yyyy-MM-dd} ~ {period.EndDate:yyyy-MM-dd}";
        string PeriodText() => preview.Binding?.Period is { } period ? FormatDates(period) : en ? "All dates" : "전체 기간";
        if (reanalyze is not null && (allowFullPreview || applyDatabase is not null) && preview.Binding is not null)
        {
            clearPeriod.Text = en ? "All dates" : "전체 기간으로";
            controls.Controls.AddRange([choosePeriod, clearPeriod]);
        }
        layout.Controls.Add(controls, 0, 1);
        var summary = new Label { Name = "foregroundImportSummary", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var rejectionReasons = new Button { Name = "processImportRejectionReasons", AutoSize = true, Dock = DockStyle.Right,
            Text = en ? "Exclusion reasons" : "제외 사유별 건수", Visible = false };
        var summaryHost = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1 };
        summaryHost.ColumnStyles.Add(new(SizeType.Percent, 100));
        summaryHost.ColumnStyles.Add(new(SizeType.AutoSize));
        summaryHost.Controls.Add(summary, 0, 0);
        summaryHost.Controls.Add(rejectionReasons, 1, 0);
        layout.Controls.Add(summaryHost, 0, 2);
        var gridHost = new Panel { Dock = DockStyle.Fill };
        var grids = new Dictionary<int, (DataGridView Grid, int FilterKey, int Offset)>();
        DataGridView? activeGrid = null;
        string[] headings = en ? ["Backup app", "Backup interval", "Result and reason", "Intervals to add"] : ["백업 앱", "백업 기록 구간", "결과와 이유", "추가할 구간"];
        int[] weights = [18, 26, 28, 28];
        var foregroundRows = new PreviewRows<ForegroundPreviewRow>(preview.Rows, row => row.Default.Segments.Count);
        var edgeRows = new PreviewRows<ForegroundPreviewRow>(preview.Rows, row => row.WithEdges.Segments.Count);
        var idleRows = new PreviewRows<IdlePreviewRow>(preview.IdleRows ?? [], row => row.Decision == IdleImportDecision.AddWhole ? 1 : 0);
        var processRows = new PreviewRows<ProcessPreviewRow>(preview.ProcessRows ?? [], row => row.CandidateCount);
        var recorderRows = new PreviewRows<RecorderPreviewRow>(preview.Recorder?.Rows ?? [], row => row.Entry is not null ? 1 : 0);
        IReadOnlyList<ForegroundPreviewRow> visible = [];
        IReadOnlyList<IdlePreviewRow> idleVisible = [];
        IReadOnlyList<ProcessPreviewRow> processVisible = [];
        IReadOnlyList<RecorderPreviewRow> recorderVisible = [];
        ForegroundImportRow Plan(ForegroundPreviewRow row) => edges.Checked ? row.WithEdges : row.Default;
        string Describe(bool canAdd, string reason) => en
            ? (canAdd ? "Add: " : "Skip: ") + reason
            : (canAdd ? "추가: " : "제외: ") + reason;
        string Intervals(ForegroundImportRow plan) => string.Join("\r\n",
            plan.Segments.Select(s => $"{Format(s.Start)} ~ {Format(s.End)}"));
        string Cell(int view, int rowIndex, int column) => view == recorderView ? column switch
        {
            0 => en ? $"Windows events: add {recorderVisible[rowIndex].Events.Count:N0} / {recorderVisible[rowIndex].LinkedEvents:N0} linked"
                : $"Windows 이벤트: 연결 {recorderVisible[rowIndex].LinkedEvents:N0}개 중 {recorderVisible[rowIndex].Events.Count:N0}개 추가",
            1 => $"{Format(recorderVisible[rowIndex].Start)} ~ {Format(recorderVisible[rowIndex].End)}",
            2 => Describe(recorderVisible[rowIndex].Entry is not null, RecorderReason(recorderVisible[rowIndex].Decision, en)),
            _ => ""
        } : view == processView ? column switch
        {
            0 => $"{processVisible[rowIndex].App} (PID {processVisible[rowIndex].Pid})",
            1 => $"{Format(processVisible[rowIndex].Start)} ~ {Format(processVisible[rowIndex].End)}",
            2 => Describe(processVisible[rowIndex].CandidateCount > 0, DescribeProcessReason(processVisible[rowIndex], en)),
            _ => processVisible[rowIndex] is { Entries: not null } row && (row.EndUnconfirmed || row.Decision == ProcessImportDecision.AddGapSegments)
                ? string.Join("\r\n", processVisible[rowIndex].Entries!.Select(entry => $"{Format(entry.Segment.Start)} ~ {Format(entry.Segment.End)}"))
                : ""
        } : view == idleView ? column switch
        {
            0 => idleVisible[rowIndex].App,
            1 => $"{Format(idleVisible[rowIndex].Start)} ~ {Format(idleVisible[rowIndex].End)}",
            2 => Describe(idleVisible[rowIndex].Decision == IdleImportDecision.AddWhole, IdleReason(idleVisible[rowIndex].Decision, en)),
            _ => ""
        } : column switch
        {
            0 => visible[rowIndex].App,
            1 => $"{Format(visible[rowIndex].Start)} ~ {Format(visible[rowIndex].End)}",
            2 => Describe(Plan(visible[rowIndex]).Segments.Count > 0, Reason(visible[rowIndex], Plan(visible[rowIndex]).Decision, en)),
            _ => Intervals(Plan(visible[rowIndex]))
        };
        int VisibleCount(int view) => view == recorderView ? recorderVisible.Count : view == processView ? processVisible.Count
            : view == idleView ? idleVisible.Count : visible.Count;

        DataGridView CreateGrid(int view)
        {
            var name = view == idleView ? "idleImportGrid" : view == processView ? "processImportGrid"
                : view == recorderView ? "recorderImportGrid" : "foregroundImportGrid";
            var grid = new DataGridView { Name = name, Dock = DockStyle.Fill, Visible = false, VirtualMode = true, ReadOnly = true,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
            grid.RowTemplate.Height = (Font.Height * 2) + 10;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            for (var i = 0; i < (view == 0 || view == processView ? 4 : 3); i++)
            {
                var heading = i == 0 && view == recorderView ? (en ? "Linked events" : "연결 이벤트") : headings[i];
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heading, FillWeight = weights[i], SortMode = DataGridViewColumnSortMode.NotSortable });
            }
            grid.CellValueNeeded += (_, e) =>
            {
                if (e.RowIndex >= 0 && grids.TryGetValue(view, out var page) && page.Offset + e.RowIndex < VisibleCount(view))
                    e.Value = Cell(view, page.Offset + e.RowIndex, e.ColumnIndex);
            };
            grid.CellToolTipTextNeeded += (_, e) =>
            {
                if (e.ColumnIndex < 0 || e.RowIndex < 0 || !grids.TryGetValue(view, out var page)
                    || page.Offset + e.RowIndex >= VisibleCount(view)) return;
                var index = page.Offset + e.RowIndex;
                e.ToolTipText = Cell(view, index, e.ColumnIndex);
                if (view == 0 && e.ColumnIndex == 2 && Plan(visible[index]).Decision == ForegroundImportDecision.SameAppOverlapSkipped)
                {
                    var row = visible[index];
                    e.ToolTipText += "\r\n" + (row.WithEdges.Segments.Count > 0
                        ? (en ? "With the option on, add only:\r\n" : "옵션을 켜면 아래 시간만 추가:\r\n") + Intervals(row.WithEdges)
                        : Reason(row, row.WithEdges.Decision, en));
                }
                if (view == processView && e.ColumnIndex == 2 && processVisible[index].MatchDetail is { } detail)
                {
                    var missing = en ? "(path unavailable)" : "(경로 정보 없음)";
                    var paths = detail.CurrentPaths.Count == 0 ? (en ? "(no candidates)" : "(후보 없음)")
                        : string.Join("\r\n", detail.CurrentPaths.Select(path => string.IsNullOrWhiteSpace(path) ? missing : path));
                    e.ToolTipText += (en ? "\r\nBackup path: " : "\r\n백업 경로: ")
                        + (string.IsNullOrWhiteSpace(detail.BackupPath) ? missing : detail.BackupPath)
                        + (en ? "\r\nCurrent candidate paths:\r\n" : "\r\n현재 후보 경로:\r\n") + paths;
                }
            };
            gridHost.Controls.Add(grid);
            return grid;
        }
        layout.Controls.Add(gridHost, 0, 3);
        var pager = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Visible = false };
        var pageLabel = new Label { Name = "importPageRange", AutoSize = true, Margin = new Padding(8, 8, 8, 0) };
        previousPage.Text = en ? "Previous page" : "이전 페이지";
        nextPage.Text = en ? "Next page" : "다음 페이지";
        previousPage.Click += (_, _) => RefreshRows(-1);
        nextPage.Click += (_, _) => RefreshRows(1);
        pager.Controls.AddRange([previousPage, pageLabel, nextPage]);
        layout.Controls.Add(pager, 0, 4);
        safetyBackup.Checked = requireSafetyBackup || (viewState?.CreateSafetyBackup ?? true);
        safetyBackup.Enabled = !requireSafetyBackup;
        if (applyDatabase is not null && safetyBackupDirectory is not null)
        {
            safetyBackup.Text = requireSafetyBackup
                ? (en ? "Safety backup required before importing" : "가져오기 전 안전 백업 필수")
                : (en ? "Create a safety backup before importing" : "가져오기 전 안전 백업 만들기");
            layout.Controls.Add(safetyBackup, 0, 5);
        }

        var analysisPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Visible = false };
        var analysisProgress = new ProgressBar { Name = "importAnalysisProgress", Width = 100, Height = 16,
            Visible = false, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 28 };
        var analysisStatus = new Label { Name = "importAnalysisStatus", AutoSize = true, Margin = new Padding(3, 3, 3, 3) };
        analysisPanel.Controls.AddRange([analysisProgress, analysisStatus]);
        layout.Controls.Add(analysisPanel, 0, 6);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        close = new Button { Name = "closeForegroundImportPreview", AutoSize = true, Text = en ? "Close" : "닫기", DialogResult = DialogResult.Cancel };
        footer.Controls.Add(close);
        if (reanalyze is not null)
        {
            refresh.Text = en ? "Analyze again" : "다시 분석";
            footer.Controls.Add(refresh);
        }
        if (build is not null)
        {
            create.Text = en ? "Create test database..." : "검증용 DB 만들기…";
            create.Click += async (_, _) => await CreateResultAsync(PickFolder, Confirm, showDialogs: true);
            footer.Controls.Add(create);
        }
        if (applyDatabase is not null)
        {
            apply.Text = en ? "Import into current DB..." : "현재 DB에 가져오기…";
            apply.Click += (_, _) =>
            {
                if (building || analyzing || applyBlocked || TotalIntervals == 0) return;
                var message = en
                    ? $"Recheck and add records to the database below?\r\nForeground: {segments:N0}\r\nIdle: {idleCount:N0}\r\nProcess runtime: {processCount:N0}\r\nActiveLogbook runtime: {recorderCount:N0}\r\nWindows events: {eventCount:N0}\r\n\r\nRecording pauses during apply only. Existing records and settings are kept. Imported runtime can change historical coverage.\r\n\r\n{applyDatabase}"
                    : $"아래 DB에 추가할 기록을 다시 확인하고 가져올까요?\r\n전경 앱 기록: {segments:N0}개\r\n유휴 기록: {idleCount:N0}개\r\n프로세스 실행 기록: {processCount:N0}개\r\nActiveLogbook 실행 기록: {recorderCount:N0}개\r\nWindows 이벤트: {eventCount:N0}개\r\n\r\n적용 중에만 기록을 잠시 멈춥니다. 기존 기록과 설정은 유지되며, 추가된 실행 기록에 따라 과거 추적률은 달라질 수 있습니다.\r\n\r\n{applyDatabase}";
                if (safetyBackupDirectory is not null)
                    message += requireSafetyBackup || safetyBackup.Checked
                        ? (en ? "\r\n\r\nSafety backup folder:\r\n" : "\r\n\r\n안전 백업 저장 폴더:\r\n") + safetyBackupDirectory
                        : (en ? "\r\n\r\nNo safety backup will be created." : "\r\n\r\n안전 백업을 만들지 않습니다.");
                message += (en ? "\r\n\r\nImport dates: " : "\r\n\r\n가져올 기간: ") + PeriodText();
                if (MessageBox.Show(this, message, Text, MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK)
                    DialogResult = DialogResult.OK;
            };
            footer.Controls.Add(apply);
        }
        layout.Controls.Add(footer, 0, 7);
        Controls.Add(layout);
        AcceptButton = CancelButton = close;
        Shown += (_, _) => close.Focus();

        void RefreshRows(int pageDelta = 0)
        {
            var showIdle = ShowIdle();
            var showProcess = ShowProcess();
            var showRecorder = ShowRecorder();
            rejectionReasons.Visible = showProcess && !preview.ProcessAnalysisUnavailable && processRows.ExcludedCount > 0;
            rejectionReasons.Enabled = !analyzing && !building;
            var foreground = edges.Checked ? edgeRows : foregroundRows;
            var selectedFilter = filter.SelectedIndex;
            edges.Visible = !showIdle && !showProcess && !showRecorder;
            segments = foreground.IntervalCount;
            var notice = BuildNotice();
            noticeLabel.Text = (allowFullPreview || applyDatabase is not null) && !applyBlocked
                ? notice + "\r\n" + (en ? $"Eligible: {segments:N0} foreground, {idleCount:N0} idle, {processCount:N0} process, {recorderCount:N0} recorder, {eventCount:N0} events."
                    : $"추가 후보: 전경 {segments:N0}개, 유휴 {idleCount:N0}개, 프로세스 {processCount:N0}개, 앱 실행 {recorderCount:N0}개, 이벤트 {eventCount:N0}개")
                : notice;
            apply.Enabled = !building && !analyzing && !applyBlocked && TotalIntervals > 0;
            create.Enabled = !building && !analyzing && !applyBlocked && recordType.SelectedIndex == 0 && segments > 0;
            if (showRecorder)
            {
                recorderVisible = recorderRows.ForFilter(selectedFilter);
                var excludedEvents = preview.Recorder?.ExcludedEvents ?? 0;
                summary.Text = preview.RecorderAnalysisUnavailable
                    ? (en ? "Recorder and event data could not be analyzed." : "앱 실행 기록과 Windows 이벤트를 분석할 수 없습니다.")
                    : en ? $"Runtime: {recorderCount:N0} candidates / {recorderRows.Count - recorderCount:N0} excluded | Events: {eventCount:N0} candidates / {excludedEvents:N0} excluded"
                         : $"앱 실행: 후보 {recorderCount:N0}개 / 제외 {recorderRows.Count - recorderCount:N0}개  |  이벤트: 후보 {eventCount:N0}개 / 제외 {excludedEvents:N0}개";
            }
            else if (showProcess)
            {
                processVisible = processRows.ForFilter(selectedFilter);
                summary.Text = preview.ProcessAnalysisUnavailable
                    ? (en ? "Process runtime could not be analyzed." : "프로세스 실행 기록을 분석할 수 없습니다.")
                    : Summary(processRows.CandidateCount, processRows.ExcludedCount, processVisible.Count);
            }
            else if (showIdle)
            {
                idleVisible = idleRows.ForFilter(selectedFilter);
                summary.Text = preview.IdleAnalysisUnavailable
                    ? (en ? "Idle data could not be analyzed." : "유휴 기록을 분석할 수 없습니다.")
                    : Summary(idleCount, idleRows.Count - idleCount, idleVisible.Count);
            }
            else
            {
                visible = foreground.ForFilter(selectedFilter);
                summary.Text = en
                    ? $"Can be added: {foreground.CandidateCount:N0} records ({segments:N0} intervals) | Excluded: {foreground.ExcludedCount:N0} | Showing: {visible.Count:N0}"
                    : $"추가 가능: {foreground.CandidateCount:N0}개 기록 ({segments:N0}개 구간)  |  제외: {foreground.ExcludedCount:N0}개  |  표시: {visible.Count:N0}개";
            }

            var view = recordType.SelectedIndex;
            var filterKey = selectedFilter + (view == 0 && edges.Checked ? filter.Items.Count : 0);
            if (!grids.TryGetValue(view, out var cached)) cached = (CreateGrid(view), -1, 0);
            var grid = cached.Grid;
            var total = VisibleCount(view);
            var lastPage = Math.Max(0, total - 1) / PageSize;
            var page = cached.FilterKey == filterKey ? Math.Clamp(cached.Offset / PageSize + pageDelta, 0, lastPage) : 0;
            var offset = page * PageSize;
            var count = Math.Min(PageSize, total - offset);
            var pageChanged = cached.FilterKey != filterKey || cached.Offset != offset;
            if (pageChanged)
            {
                grids[view] = (grid, filterKey, offset);
                if (grid.RowCount != count) grid.RowCount = count;
                if (grid.CurrentRow is { Selected: true } currentRow) currentRow.Selected = false;
                if (grid.Visible && count > 0 && grid.FirstDisplayedScrollingRowIndex > 0) grid.FirstDisplayedScrollingRowIndex = 0;
                grid.Invalidate();
            }
            if (activeGrid != grid)
            {
                gridHost.SuspendLayout();
                if (activeGrid is not null) activeGrid.Visible = false;
                activeGrid = grid;
                grid.Visible = true;
                gridHost.ResumeLayout();
                if (pageChanged && grid.RowCount > 0 && grid.FirstDisplayedScrollingRowIndex > 0)
                    grid.FirstDisplayedScrollingRowIndex = 0;
            }
            pager.Visible = total > PageSize;
            previousPage.Enabled = !building && !analyzing && page > 0;
            nextPage.Enabled = !building && !analyzing && page < lastPage;
            pageLabel.Text = count == 0 ? "" : $"{offset + 1:N0} - {offset + count:N0} / {total:N0}";
        }

        string Summary(int eligible, int excluded, int shown) => en
            ? $"Can be added: {eligible:N0} | Excluded: {excluded:N0} | Showing: {shown:N0}"
            : $"추가 가능: {eligible:N0}개  |  제외: {excluded:N0}개  |  표시: {shown:N0}개";
        filter.SelectedIndexChanged += (_, _) => RefreshRows();
        edges.CheckedChanged += (_, _) => RefreshRows();
        recordType.SelectedIndexChanged += (_, _) => RefreshRows();
        UpdateAnalysis();
        filter.SelectedIndex = Math.Clamp(viewState?.FilterIndex ?? 0, 0, filter.Items.Count - 1);
        rejectionReasons.Click += (_, _) =>
        {
            var counts = CountProcessExclusions(processRows.ForFilter(2), en);
            CenteredMessageDialog.Show(this, string.Join("\r\n", counts.Select(item => en
                ? $"{item.Reason}: {item.Count:N0}" : $"{item.Reason}: {item.Count:N0}건")),
                rejectionReasons.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        if (reanalyze is not null)
        {
            choosePeriod.Click += async (_, _) =>
            {
                var period = preview.Binding?.Period;
                var selected = SummaryPeriodRangeForm.PickBackupImportPeriod(this, en, DateTime.Today, period);
                if (selected is null || selected == period) return;
                await ReanalyzeAsync(selected);
            };
            clearPeriod.Click += async (_, _) => await ReanalyzeAsync(null);
            refresh.Click += async (_, _) => await ReanalyzeAsync(preview.Binding?.Period);
        }

        void UpdateAnalysis()
        {
            applyBlocked = CurrentFirstForegroundLiveImport.AnalysisFailed(preview);
            idleCount = preview.IdleRows?.Count(row => row.Decision == IdleImportDecision.AddWhole) ?? 0;
            processCount = preview.ProcessRows?.Sum(row => row.CandidateCount) ?? 0;
            recorderCount = preview.Recorder?.Rows.Count(row => row.Entry is not null) ?? 0;
            eventCount = preview.Recorder?.Rows.Sum(row => row.Events.Count) ?? 0;
            choosePeriod.Text = en ? $"Import dates: {PeriodText()}..." : $"가져올 기간: {PeriodText()}…";
            clearPeriod.Visible = preview.Binding?.Period is not null;
        }

        async Task ReanalyzeAsync(BackupImportPeriod? period)
        {
            if (reanalyze is null || building || analyzing) return;
            analyzing = true;
            choosePeriod.Enabled = clearPeriod.Enabled = refresh.Enabled = close.Enabled = false;
            apply.Enabled = create.Enabled = edges.Enabled = filter.Enabled = recordType.Enabled = safetyBackup.Enabled = false;
            previousPage.Enabled = nextPage.Enabled = false;
            rejectionReasons.Enabled = false;
            var dates = period is not null ? FormatDates(period) : en ? "all dates" : "전체 기간";
            analysisStatus.Text = en ? $"Analyzing backup records: {dates}..." : $"백업 기록 분석 중: {dates}…";
            analysisProgress.Visible = analysisPanel.Visible = true;
            try
            {
                var result = await reanalyze(period);
                if (IsDisposed) return;
                preview = result;
                foregroundRows = new(preview.Rows, row => row.Default.Segments.Count);
                edgeRows = new(preview.Rows, row => row.WithEdges.Segments.Count);
                idleRows = new(preview.IdleRows ?? [], row => row.Decision == IdleImportDecision.AddWhole ? 1 : 0);
                processRows = new(preview.ProcessRows ?? [], row => row.CandidateCount);
                recorderRows = new(preview.Recorder?.Rows ?? [], row => row.Entry is not null ? 1 : 0);
                UpdateAnalysis();
                foreach (var (grid, _, _) in grids.Values) grid.Dispose();
                grids.Clear();
                activeGrid = null;
                analysisStatus.Text = applyBlocked
                    ? (en ? "Analysis finished, but some records could not be verified." : "분석을 마쳤지만 일부 기록을 분석하지 못했습니다.")
                    : (en ? "Analysis complete." : "분석 완료");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (!IsDisposed)
                    analysisStatus.Text = en ? "Analysis failed. The previous results are still available."
                        : "분석하지 못했습니다. 이전 결과는 그대로 유지했습니다.";
            }
            finally
            {
                analyzing = false;
                if (!IsDisposed)
                {
                    analysisProgress.Visible = false;
                    choosePeriod.Enabled = clearPeriod.Enabled = refresh.Enabled = close.Enabled = true;
                    edges.Enabled = filter.Enabled = recordType.Enabled = true;
                    safetyBackup.Enabled = !requireSafetyBackup;
                    RefreshRows();
                }
            }
        }
    }

    internal sealed class PreviewRows<T>(IReadOnlyList<T> rows, Func<T, int> countIntervals)
    {
        private (List<T> Candidates, List<T> Excluded, long Intervals)? partition;

        internal int Count => rows.Count;
        internal long IntervalCount => Partition.Intervals;
        internal int CandidateCount => Partition.Candidates.Count;
        internal int ExcludedCount => Partition.Excluded.Count;

        internal IReadOnlyList<T> ForFilter(int index) => index switch
        {
            1 => Partition.Candidates,
            2 => Partition.Excluded,
            _ => rows
        };

        private (List<T> Candidates, List<T> Excluded, long Intervals) Partition => partition ??= BuildPartition();

        private (List<T>, List<T>, long) BuildPartition()
        {
            var candidates = new List<T>();
            var excluded = new List<T>();
            long intervals = 0;
            foreach (var row in rows)
            {
                var count = countIntervals(row);
                (count > 0 ? candidates : excluded).Add(row);
                intervals += count;
            }
            return (candidates, excluded, intervals);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if ((building || analyzing) && e.CloseReason is CloseReason.UserClosing or CloseReason.FormOwnerClosing) e.Cancel = true;
        base.OnFormClosing(e);
    }

    private string? PickFolder()
    {
        using var picker = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = en
            ? "Choose where to create a new test data folder" : "새 검증용 데이터 폴더를 만들 위치 선택" };
        return picker.ShowDialog(this) == DialogResult.OK ? picker.SelectedPath : null;
    }

    private bool Confirm(long count) => MessageBox.Show(this, en
        ? $"Add {count:N0} foreground intervals to a new test database based on this preview? The running database is unchanged. Records captured after preview are not included. The test settings copy has automatic backup turned off."
        : $"이 미리보기 기준으로 전경 기록 {count:N0}개 구간을 새 검증용 DB에 추가할까요? 현재 DB는 바뀌지 않으며, 분석 이후 기록은 포함되지 않습니다. 검증용 설정 복사본에서는 자동 백업을 끕니다.",
        Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK;

    internal async Task CreateResultAsync(Func<string?> pickFolder, Func<long, bool> confirm, bool showDialogs = false)
    {
        if (building || analyzing || build is null || applyBlocked || recordType.SelectedIndex != 0 || segments == 0) return;
        var policy = Policy;
        var count = segments;
        building = true;
        var canGoBack = previousPage.Enabled;
        var canGoForward = nextPage.Enabled;
        previousPage.Enabled = nextPage.Enabled = false;
        choosePeriod.Enabled = clearPeriod.Enabled = false;
        apply.Enabled = create.Enabled = edges.Enabled = filter.Enabled = recordType.Enabled = close.Enabled = refresh.Enabled = safetyBackup.Enabled = false;
        try
        {
            if (!confirm(count) || pickFolder() is not { } folder) return;
            ForegroundImportTestOutput output;
            using (var progress = showDialogs ? new OperationProgressForm(Text,
                en ? "Building and verifying the separate test database..." : "별도 검증용 DB를 만들고 확인하는 중…") : null)
            {
                progress?.ShowCentered(this);
                output = await build(policy, folder);
            }
            if (showDialogs && !IsDisposed)
                MessageBox.Show(this, (en ? $"Test folder created. Added intervals: {output.Database.Imported.Count:N0}\r\n"
                    : $"검증용 폴더를 만들었습니다. 추가된 구간: {output.Database.Imported.Count:N0}개\r\n") + output.DirectoryPath,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (showDialogs)
        {
            if (!IsDisposed) MessageBox.Show(this, (en ? "Could not create a test database.\r\n" : "검증용 DB를 만들지 못했습니다.\r\n") + ex.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            building = false;
            if (!IsDisposed)
            {
                edges.Enabled = filter.Enabled = recordType.Enabled = close.Enabled = refresh.Enabled = true;
                safetyBackup.Enabled = !requireSafetyBackup;
                previousPage.Enabled = canGoBack;
                nextPage.Enabled = canGoForward;
                choosePeriod.Enabled = clearPeriod.Enabled = true;
                create.Enabled = segments > 0;
                apply.Enabled = TotalIntervals > 0;
            }
        }
    }

    private static string Format(DateTimeOffset? value) => value?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") ?? "-";
    private static string PeriodBoundaryLabel(bool en) => en ? "Crosses the selected dates" : "선택한 기간의 경계에 걸침";

    private static string RecorderReason(RecorderImportDecision decision, bool en) => (en, decision) switch
    {
        (_, RecorderImportDecision.PeriodBoundary) => PeriodBoundaryLabel(en),
        (true, RecorderImportDecision.AddWhole) => "Can add session in a recorder gap",
        (false, RecorderImportDecision.AddWhole) => "미실행 구간에 실행 기록 추가 가능",
        (true, RecorderImportDecision.CurrentOverlap) => "Overlaps current recorder runtime",
        (false, RecorderImportDecision.CurrentOverlap) => "현재 앱 실행 기록과 겹침",
        (true, RecorderImportDecision.BackupOverlap) => "Overlaps another backup session",
        (false, RecorderImportDecision.BackupOverlap) => "백업 앱 실행 기록끼리 겹침",
        (true, RecorderImportDecision.Unclosed) => "Backup end time unavailable",
        (false, RecorderImportDecision.Unclosed) => "백업 종료 시각 없음",
        (true, _) => "Invalid or zero-length interval",
        (false, _) => "잘못됐거나 길이가 0인 구간"
    };

    internal static IReadOnlyList<(string Reason, int Count)> CountProcessExclusions(IEnumerable<ProcessPreviewRow> rows, bool en) =>
        rows.Where(row => row.CandidateCount == 0).GroupBy(row => (row.Decision, row.MatchDetail?.Issue))
            .Select(group => (Reason: DescribeProcessReason(group.First(), en), Count: group.Count()))
            .OrderByDescending(item => item.Count).ThenBy(item => item.Reason, StringComparer.CurrentCulture).ToArray();

    private static string DescribeProcessReason(ProcessPreviewRow row, bool en)
    {
        if (row.Decision == ProcessImportDecision.UnresolvedApp && row.MatchDetail is { } match)
            return AppMatchReason(match.Issue, en);
        if (row.EndUnconfirmed && row.CandidateCount > 0)
            return row.Decision == ProcessImportDecision.AddGapSegments
                ? (en ? "Observed parts in recorder gaps; end unconfirmed" : "미실행 구간 중 관측된 부분만 · 종료 미확인")
                : (en ? "Through last observation; end unconfirmed" : "마지막 관측까지 · 종료 미확인");
        return ProcessReason(row, en);
    }

    private static string ProcessReason(ProcessPreviewRow row, bool en) => (en, row.Decision) switch
    {
        (_, ProcessImportDecision.PeriodBoundary) => PeriodBoundaryLabel(en),
        (true, ProcessImportDecision.AddWhole) when row.Start == row.End => "Recorder gap: can add 0-second observation",
        (false, ProcessImportDecision.AddWhole) when row.Start == row.End => "미실행 구간: 0초 관측 추가 가능",
        (true, ProcessImportDecision.AddWhole) => "Recorder gap: can add full record",
        (false, ProcessImportDecision.AddWhole) => "미실행 구간: 전체 기록 추가 가능",
        (true, ProcessImportDecision.RecorderRunning) => "Overlaps current ActiveLogbook runtime",
        (false, ProcessImportDecision.RecorderRunning) => "현재 ActiveLogbook 실행 구간과 겹침",
        (true, ProcessImportDecision.AddGapSegments) => "Can add only the parts in recorder gaps",
        (false, ProcessImportDecision.AddGapSegments) => "미실행 부분만 추가 가능",
        (true, ProcessImportDecision.UnverifiedGap) => "Not enough evidence to split this record",
        (false, ProcessImportDecision.UnverifiedGap) => "경계를 나눌 관측 또는 시간 정보 부족",
        (true, ProcessImportDecision.CurrentDuplicate) => "Already recorded: same app, PID, and start time",
        (false, ProcessImportDecision.CurrentDuplicate) => "이미 기록됨: 같은 앱·PID·시작 시각",
        (true, ProcessImportDecision.CurrentIdentityConflict) => "Needs review: same app and PID overlap current records",
        (false, ProcessImportDecision.CurrentIdentityConflict) => "확인 필요: 현재 기록과 같은 앱·PID의 시간이 겹침",
        (true, ProcessImportDecision.BackupIdentityConflict) => "Needs review: same app and PID conflict within backup",
        (false, ProcessImportDecision.BackupIdentityConflict) => "확인 필요: 백업 안에서 같은 앱·PID 기록이 충돌함",
        (true, ProcessImportDecision.Unclosed) => "End and observation bounds unavailable",
        (false, ProcessImportDecision.Unclosed) => "종료 시각이 없고 관측 범위도 확인할 수 없음",
        (true, ProcessImportDecision.UnresolvedApp) => "Cannot identify which app this backup record belongs to",
        (false, ProcessImportDecision.UnresolvedApp) => "이 백업 기록이 어느 앱의 것인지 확인할 수 없음",
        (true, _) => "Invalid timestamps or process data",
        (false, _) => "시각 또는 프로세스 데이터 오류"
    };

    private static string IdleReason(IdleImportDecision decision, bool en) => (en, decision) switch
    {
        (_, IdleImportDecision.PeriodBoundary) => PeriodBoundaryLabel(en),
        (true, IdleImportDecision.AddWhole) => "No overlap",
        (false, IdleImportDecision.AddWhole) => "겹침 없음",
        (true, IdleImportDecision.CurrentActivityOverlap) => "Overlaps current activity or idle time",
        (false, IdleImportDecision.CurrentActivityOverlap) => "현재 활동 또는 유휴 기록과 겹침",
        (true, IdleImportDecision.BackupForegroundOverlap) => "Overlaps backup foreground activity",
        (false, IdleImportDecision.BackupForegroundOverlap) => "백업의 전경 활동과 겹침",
        (true, IdleImportDecision.BackupIdleOverlap) => "Overlaps another backup idle record",
        (false, IdleImportDecision.BackupIdleOverlap) => "백업의 다른 유휴 기록과 겹침",
        (true, IdleImportDecision.UnclosedBackup) => "Backup end time unavailable",
        (false, IdleImportDecision.UnclosedBackup) => "백업 종료 시각 없음",
        (true, IdleImportDecision.UnresolvedApp) => "Cannot identify the app linked to this backup record",
        (false, IdleImportDecision.UnresolvedApp) => "이 백업 기록에 연결된 앱을 확인할 수 없음",
        (true, _) => "Invalid or zero-length interval",
        (false, _) => "잘못됐거나 길이가 0인 구간"
    };

    private static string Reason(ForegroundPreviewRow row, ForegroundImportDecision reason, bool en) => (en, reason) switch
    {
        (_, ForegroundImportDecision.PeriodBoundary) => PeriodBoundaryLabel(en),
        (true, ForegroundImportDecision.AddWhole) => row.EndUnconfirmed ? "Through last observation; end unconfirmed" : "No current record overlaps this time",
        (false, ForegroundImportDecision.AddWhole) => row.EndUnconfirmed ? "마지막 관측까지 · 종료 미확인" : "현재 기록과 겹치지 않아 전체 추가",
        (true, ForegroundImportDecision.AddEdges) => row.EndUnconfirmed ? "Add non-overlapping edges; end unconfirmed"
            : "Same app: add only the parts before or after the overlap",
        (false, ForegroundImportDecision.AddEdges) => row.EndUnconfirmed ? "겹치기 전·후만 추가 · 종료 미확인"
            : "같은 앱이므로 겹치기 전·후(앞뒤)만 추가",
        (true, ForegroundImportDecision.DifferentAppOverlap) => "Overlaps a different current app",
        (false, ForegroundImportDecision.DifferentAppOverlap) => "현재의 다른 앱과 겹침",
        (true, ForegroundImportDecision.CurrentIdleOverlap) => "Overlaps current idle time",
        (false, ForegroundImportDecision.CurrentIdleOverlap) => "현재 유휴 기록과 겹침",
        (true, ForegroundImportDecision.SameAppOverlapSkipped) => "Same app overlap; the edges option is off",
        (false, ForegroundImportDecision.SameAppOverlapSkipped) => "같은 앱과 겹침 · 앞뒤 추가 옵션 꺼짐",
        (true, ForegroundImportDecision.NoEligibleEdges) => "No time before or after the same-app overlap",
        (false, ForegroundImportDecision.NoEligibleEdges) => "같은 앱과 겹치기 전·후에 추가할 시간이 없음",
        (_, ForegroundImportDecision.UnresolvedApp) => AppMatchReason(row.AppMatchIssue, en),
        (true, ForegroundImportDecision.UnresolvedCurrentApp) => "Cannot verify which current app occupies the overlapping time",
        (false, ForegroundImportDecision.UnresolvedCurrentApp) => "겹치는 현재 기록이 어느 앱인지 확인할 수 없음",
        (true, ForegroundImportDecision.OverlappingBackupRows) => "Backup records overlap each other",
        (false, ForegroundImportDecision.OverlappingBackupRows) => "백업 내 기록끼리 겹침",
        (true, ForegroundImportDecision.UnclosedBackup) => "Backup end time unavailable",
        (false, ForegroundImportDecision.UnclosedBackup) => "백업 종료 시각 없음",
        (true, ForegroundImportDecision.AmbiguousDuration) => "Backup observations or duration do not verify the edges",
        (false, ForegroundImportDecision.AmbiguousDuration) => "백업 관측·사용 시간으로 앞뒤 구간을 검증할 수 없음",
        (true, ForegroundImportDecision.AddObservation) => row.EndUnconfirmed ? "0-second observation; end unconfirmed" : "0-second observation; no usage time added",
        (false, ForegroundImportDecision.AddObservation) => row.EndUnconfirmed ? "0초 관측 · 종료 미확인" : "0초 관측 · 사용 시간 추가 없음",
        (true, ForegroundImportDecision.CurrentObservationExists) => "Current foreground record already covers this observation time",
        (false, ForegroundImportDecision.CurrentObservationExists) => "이 시각에 현재 전경 기록이 이미 있음",
        (true, _) => "Invalid timestamps or duration",
        _ => "시각 또는 사용 시간 값이 잘못됨"
    };

    private static string AppMatchReason(ForegroundAppMatchIssue? issue, bool en) => (en, issue) switch
    {
        (true, ForegroundAppMatchIssue.DifferentPath) => "Same app name, but executable paths differ",
        (false, ForegroundAppMatchIssue.DifferentPath) => "앱 이름은 같지만 실행 파일 경로가 다름",
        (true, ForegroundAppMatchIssue.MissingPath) => "Same app name, but an executable path is missing",
        (false, ForegroundAppMatchIssue.MissingPath) => "앱 이름은 같지만 실행 파일 경로 정보가 없음",
        (true, ForegroundAppMatchIssue.DuplicateBackupName) => "Multiple apps with the same name in the backup",
        (false, ForegroundAppMatchIssue.DuplicateBackupName) => "백업에 같은 이름의 앱이 여러 개 있음",
        (true, ForegroundAppMatchIssue.DuplicateCurrentName) => "Multiple apps with the same name in current data",
        (false, ForegroundAppMatchIssue.DuplicateCurrentName) => "현재 데이터에 같은 이름의 앱이 여러 개 있음",
        (true, ForegroundAppMatchIssue.MissingBackupApp) => "This backup record has no linked app",
        (false, ForegroundAppMatchIssue.MissingBackupApp) => "백업에 이 기록과 연결된 앱이 없음",
        (true, _) => "Cannot identify which app this backup record belongs to",
        _ => "이 백업 기록이 어느 앱의 것인지 확인할 수 없음"
    };
}
