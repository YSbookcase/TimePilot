using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

internal sealed class CurrentFirstForegroundPreviewForm : Form
{
    internal CurrentFirstForegroundPreviewForm(CurrentFirstForegroundPreview preview, bool en)
    {
        Text = en ? "Backup record import preview" : "백업 기록 가져오기 미리보기";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(950, 570);
        MinimumSize = new Size(780, 440);
        ShowInTaskbar = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new(SizeType.Absolute, 38));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Absolute, 30));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = en
            ? "Foreground app records only. Current records and settings are unchanged. Nothing is imported here."
            : "전경 앱 기록만 분석합니다. 현재 기록과 설정은 바뀌지 않으며, 이 화면에서 실제로 가져오지는 않습니다." }, 0, 0);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var edges = new CheckBox { Name = "includeSameAppEdges", AutoSize = true, Text = en
            ? "Include non-overlapping edges for the same app" : "같은 앱의 겹치지 않는 앞뒤 구간도 포함", Margin = new Padding(3, 6, 14, 3) };
        var filter = new ComboBox { Name = "foregroundImportFilter", DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        filter.Items.AddRange(en ? ["All", "Can be added", "Excluded"] : ["전체", "추가 가능", "제외"]);
        controls.Controls.Add(edges);
        controls.Controls.Add(filter);
        layout.Controls.Add(controls, 0, 1);
        var summary = new Label { Name = "foregroundImportSummary", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(summary, 0, 2);
        var grid = new DataGridView { Name = "foregroundImportGrid", Dock = DockStyle.Fill, VirtualMode = true, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        grid.RowTemplate.Height = (Font.Height * 2) + 10;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        string[] headings = en ? ["Backup app", "Backup interval", "Decision", "Intervals to add"] : ["백업 앱", "백업 기록 구간", "판정", "추가할 구간"];
        int[] weights = [19, 27, 20, 34];
        for (var i = 0; i < headings.Length; i++)
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = headings[i], FillWeight = weights[i], SortMode = DataGridViewColumnSortMode.NotSortable });
        ForegroundPreviewRow[] visible = [];
        ForegroundImportRow Plan(ForegroundPreviewRow row) => edges.Checked ? row.WithEdges : row.Default;
        string Cell(int rowIndex, int column) => column switch
        {
            0 => visible[rowIndex].App,
            1 => $"{Format(visible[rowIndex].Start)} ~ {Format(visible[rowIndex].End)}",
            2 => Reason(Plan(visible[rowIndex]).Decision, en),
            _ => string.Join("\r\n", Plan(visible[rowIndex]).Segments.Select(s => $"{Format(s.Start)} ~ {Format(s.End)}"))
        };
        grid.CellValueNeeded += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < visible.Length) e.Value = Cell(e.RowIndex, e.ColumnIndex); };
        grid.CellToolTipTextNeeded += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < visible.Length && e.ColumnIndex >= 0) e.ToolTipText = Cell(e.RowIndex, e.ColumnIndex); };
        layout.Controls.Add(grid, 0, 3);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var close = new Button { Name = "closeForegroundImportPreview", AutoSize = true, Text = en ? "Close" : "닫기", DialogResult = DialogResult.Cancel };
        footer.Controls.Add(close);
        layout.Controls.Add(footer, 0, 4);
        Controls.Add(layout);
        AcceptButton = CancelButton = close;
        Shown += (_, _) => close.Focus();

        void RefreshRows()
        {
            grid.RowCount = 0;
            visible = preview.Rows.Where(row => filter.SelectedIndex == 0 || (Plan(row).Segments.Count > 0) == (filter.SelectedIndex == 1)).ToArray();
            grid.RowCount = visible.Length;
            var add = preview.Rows.Count(row => Plan(row).Segments.Count > 0);
            var segments = preview.Rows.Sum(row => (long)Plan(row).Segments.Count);
            var excluded = preview.Rows.Count - add;
            summary.Text = en ? $"Can be added: {add:N0} records ({segments:N0} intervals) | Excluded: {excluded:N0} | Showing: {visible.Length:N0}"
                : $"추가 가능: {add:N0}개 기록 ({segments:N0}개 구간)  |  제외: {excluded:N0}개  |  표시: {visible.Length:N0}개";
        }
        filter.SelectedIndexChanged += (_, _) => RefreshRows();
        edges.CheckedChanged += (_, _) => RefreshRows();
        filter.SelectedIndex = 0;
    }

    private static string Format(DateTimeOffset? value) => value?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") ?? "-";

    private static string Reason(ForegroundImportDecision reason, bool en) => (en, reason) switch
    {
        (true, ForegroundImportDecision.AddWhole) => "Can add full record",
        (false, ForegroundImportDecision.AddWhole) => "전체 구간 추가 가능",
        (true, ForegroundImportDecision.AddEdges) => "Can add edges only",
        (false, ForegroundImportDecision.AddEdges) => "앞뒤 구간만 추가 가능",
        (true, ForegroundImportDecision.DifferentAppOverlap) => "Overlaps a different current app",
        (false, ForegroundImportDecision.DifferentAppOverlap) => "현재의 다른 앱과 겹침",
        (true, ForegroundImportDecision.SameAppOverlapSkipped) => "Overlaps the same app",
        (false, ForegroundImportDecision.SameAppOverlapSkipped) => "현재의 같은 앱과 겹침",
        (true, ForegroundImportDecision.NoEligibleEdges) => "No available edges",
        (false, ForegroundImportDecision.NoEligibleEdges) => "추가할 앞뒤 구간 없음",
        (true, ForegroundImportDecision.UnresolvedApp or ForegroundImportDecision.UnresolvedCurrentApp) => "App match unconfirmed",
        (false, ForegroundImportDecision.UnresolvedApp or ForegroundImportDecision.UnresolvedCurrentApp) => "앱 연결 미확정",
        (true, ForegroundImportDecision.OverlappingBackupRows) => "Backup records overlap each other",
        (false, ForegroundImportDecision.OverlappingBackupRows) => "백업 내 기록끼리 겹침",
        (true, ForegroundImportDecision.UnclosedBackup) => "Backup end time unavailable",
        (false, ForegroundImportDecision.UnclosedBackup) => "백업 종료 시각 없음",
        (true, ForegroundImportDecision.AmbiguousDuration) => "Cannot establish usage for clipped edges",
        (false, ForegroundImportDecision.AmbiguousDuration) => "앞뒤 구간의 사용 시간을 확정할 수 없음",
        (true, _) => "Invalid or zero-length interval",
        _ => "잘못됐거나 길이가 0인 구간"
    };
}
