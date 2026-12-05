using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

internal sealed class KeepLaterLiveReviewForm : Form
{
    internal (long CurrentId, long BackupId)? AppSelection { get; private set; }
    private readonly CheckBox externalBackup = new() { Name = "createExternalRestoreBackup", AutoSize = true, Checked = true };
    internal bool CreateExternalBackup => externalBackup.Checked;

    internal KeepLaterLiveReviewForm(KeepLaterLivePackage package, UiLanguage language, bool requestBackupChoice = false)
    {
        var en = language == UiLanguage.English;
        Text = en ? "Confirm restore with records after the backup time" : "백업 생성 시각 이후 기록 유지 복원 확인";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(850, 580);
        MinimumSize = new Size(850, 580);
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new(SizeType.Absolute, 60));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Absolute, requestBackupChoice && !package.Preparation.HasUnresolvedIssues ? 66 : 48));
        layout.RowStyles.Add(new(SizeType.Absolute, 40));
        var plan = package.Preparation;
        var blocked = plan.HasUnresolvedIssues;
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = blocked
            ? (en ? "This restore cannot be applied. No database was replaced and no safety backup ZIP was created. Close this window to resume recording."
                : "이 복원은 적용할 수 없습니다. DB를 교체하거나 안전 백업 ZIP을 만들지 않았습니다. 창을 닫으면 기록을 재개합니다.") : en
            ? "Recording is paused until you apply or cancel. This replaces the database, not just a preview. Current settings are kept. A verified safety backup has been created."
            : "적용하거나 취소할 때까지 기록이 중지됩니다. 미리보기가 아니라 실제 DB를 교체합니다. 현재 설정은 유지하며 검증된 안전 백업을 생성했습니다." }, 0, 0);
        if (!blocked && requestBackupChoice && layout.GetControlFromPosition(0, 0) is Label notice)
            notice.Text = en ? "Review the analysis before applying. Recording is paused. Current settings are kept. The app always keeps an internal rollback copy when applying."
                : "적용 전 분석 결과를 확인하세요. 기록은 일시 중지 중이며 현재 설정은 유지됩니다. 적용할 때 내부 복구 사본은 항상 남깁니다.";
        var summary = new List<string>
        {
            en ? $"Backup creation time (restore cutoff): {Format(plan.ReferenceAt)}" : $"백업 생성 시각(복원 기준): {Format(plan.ReferenceAt)}",
            en ? $"Records retained: {plan.Records.Sum(r => (long)r.BackupBefore):N0} from backup / {plan.Records.Sum(r => (long)r.CurrentAtOrAfter):N0} from current data"
                : $"남길 기록: 백업 {plan.Records.Sum(r => (long)r.BackupBefore):N0}개 / 현재 {plan.Records.Sum(r => (long)r.CurrentAtOrAfter):N0}개",
            en ? $"Records from the current DB in the replaced period: {plan.Records.Sum(r => (long)r.CurrentBeforeReplaced):N0}" : $"백업으로 교체하는 기간의 현재 기록: {plan.Records.Sum(r => (long)r.CurrentBeforeReplaced):N0}개",
            en ? $"First record in backup: {Format(plan.BackupEarliest)} | First current record: {Format(plan.CurrentEarliest)}" : $"백업의 첫 기록: {Format(plan.BackupEarliest)} | 현재 DB의 첫 기록: {Format(plan.CurrentEarliest)}",
            en ? $"Blocking reasons: {plan.Blockers.Count} | Warnings: {plan.Warnings.Count}" : $"적용 차단 사유 {plan.Blockers.Count}개 | 주의 사항 {plan.Warnings.Count}개",
            ""
        };
        summary.AddRange(plan.Blockers.Select(code => "- " + BlockerLabel(code, en)));
        if (plan.CurrentEarliest is { } first && first < plan.ReferenceAt && (plan.BackupEarliest is null || first < plan.BackupEarliest))
            summary.Insert(0, en ? "Warning: the backup does not cover the earliest current records. Those records will not be carried over."
                : "주의: 백업 범위가 현재 기록보다 늦게 시작합니다. 백업에 없는 앞부분의 현재 기록은 남지 않습니다.");
        if (!blocked && !requestBackupChoice) summary.Add((en ? "Safety backup: " : "안전 백업: ") + package.SafetyPath);
        var lines = new List<string>
        {
            en ? $"Boundary-adjusted/observed-end sessions: {package.AdjustedSessions}" : $"경계 조정·관측 종료 처리 세션: {package.AdjustedSessions}개",
            en ? $"Backup records at/after cutoff omitted: {package.OmittedBackupRecords}" : $"기준 시각 이후 백업 기록 제외: {package.OmittedBackupRecords}개",
            en ? "Crossing sessions retain only the selected side. Unclosed sessions with a confirmed observation count only through that observation. Missing end evidence blocks restore."
                : "경계를 가로지르는 세션은 선택된 쪽 구간만 남깁니다. 종료 시각이 없어도 마지막 관측이 있으면 거기까지만 인정합니다. 종료 근거가 없으면 적용을 차단합니다.",
            en ? "Matched app/category metadata comes from backup. New current apps/categories are retained. Conflicting user assignments block restore."
                : "같은 앱·분류의 정보는 백업을 기준으로 합니다. 새 현재 앱·분류는 유지하며 사용자 지정 충돌은 차단합니다.",
            ""
        };
        lines.InsertRange(0, plan.Blockers.Select(s => s == "open-sessions"
            ? (en ? $"Cannot determine when recording ended: {plan.BackupOpenSessions} session(s) in the backup, {plan.CurrentOpenSessions} in the current data. Try another backup if the issue is in the backup."
                : $"종료 시각을 확인할 수 없는 기록: 백업 {plan.BackupOpenSessions}개, 현재 데이터 {plan.CurrentOpenSessions}개. 백업 쪽에 문제가 있다면 다른 ZIP을 선택해 보세요.")
            : "- " + s));
        if (blocked) lines.Insert(plan.Blockers.Count, "");
        lines.Add(en ? "Warnings:" : "주의 사항:");
        lines.AddRange(plan.Warnings.Select(s => "- " + s));
        lines.AddRange(plan.Records.Select(r => $"{r.Table}: {(en ? "backup before / current later" : "백업 이전 / 현재 이후")} = {r.BackupBefore} / {r.CurrentAtOrAfter}"));
        if (!blocked && !requestBackupChoice) lines.Add("\r\n" + (en ? "Safety backup: " : "안전 백업: ") + package.SafetyPath);
        var tabs = new TabControl { Name = "liveRestoreReviewTabs", Dock = DockStyle.Fill };
        tabs.TabPages.Add(TextPage(en ? "Summary" : "요약", "liveRestoreSummary", summary));
        tabs.TabPages.Add(SessionPage(package, en, unresolved: false));
        tabs.TabPages.Add(AppPage(package, en));
        tabs.TabPages.Add(SessionPage(package, en, unresolved: true));
        tabs.TabPages.Add(TextPage(en ? "Diagnostics" : "진단 상세", "liveRestoreDetails", lines));
        layout.Controls.Add(tabs, 0, 1);
        var consent = new CheckBox { Name = "confirmKeepLaterPolicy", Dock = DockStyle.Fill, Enabled = !blocked, Text = en
            ? "I understand the boundary/metadata policy and approve replacing this paused database."
            : "경계·앱 분류 정보 처리 규칙을 확인했으며 현재 중지된 DB 교체에 동의합니다." };
        if (requestBackupChoice && !blocked)
        {
            var options = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            options.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            options.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            externalBackup.Text = en ? "Save a separate safety backup ZIP" : "별도 안전 백업 ZIP 저장";
            options.Controls.Add(externalBackup, 0, 0);
            options.Controls.Add(consent, 0, 1);
            layout.Controls.Add(options, 0, 2);
        }
        else layout.Controls.Add(consent, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var cancel = new Button { AutoSize = true, Text = blocked ? (en ? "Close" : "닫기") : (en ? "Cancel" : "취소"), DialogResult = DialogResult.Cancel };
        var apply = new Button { Name = "applyKeepLaterRestore", AutoSize = true,
            Text = requestBackupChoice ? (en ? "Continue to confirmation" : "최종 확인으로 계속") : (en ? "Apply restore" : "복원 적용"),
            Enabled = false, DialogResult = DialogResult.OK };
        consent.CheckedChanged += (_, _) => apply.Enabled = consent.Checked && !blocked && (requestBackupChoice || File.Exists(package.ResultPath));
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(apply);
        layout.Controls.Add(buttons, 0, 3);
        Controls.Add(layout);
        AcceptButton = cancel;
        CancelButton = cancel;
        Shown += (_, _) => cancel.Focus();
    }

    private static string Format(DateTimeOffset? time) => time?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "-";

    private static string BlockerLabel(string code, bool en) => (en, code) switch
    {
        (false, "app-path-conflict") => "앱 연결: 실행 경로가 다른 항목을 확인하세요.",
        (true, "app-path-conflict") => "App mapping: review apps with different executable paths.",
        (false, "user-category-conflict" or "category-identity-conflict" or "app-category-unmapped") => "앱·분류 연결을 확정할 수 없습니다.",
        (true, "user-category-conflict" or "category-identity-conflict" or "app-category-unmapped") => "An app or category mapping is unresolved.",
        (false, "open-sessions") => "종료 시각 미확정 탭에서 확인이 필요한 기록을 보세요.",
        (true, "open-sessions") => "Review records in the Unknown end time tab.",
        _ => en ? "See Diagnostics for the remaining validation details." : "나머지 검증 내용은 진단 상세에서 확인하세요."
    };

    private static TabPage TextPage(string title, string name, IEnumerable<string> lines)
    {
        var page = new TabPage(title);
        page.Controls.Add(new TextBox { Name = name, Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Vertical, Text = string.Join("\r\n", lines) });
        return page;
    }

    private TabPage AppPage(KeepLaterLivePackage package, bool en)
    {
        string[] filters = en ? ["All", "Blocking", "Matched", "Added"] : ["전체", "적용 차단", "연결됨", "새로 추가"];
        string[] headings = en ? ["Current app", "Backup app / path", "Current path", "Status", "Current records retained"]
            : ["현재 앱", "백업 앱 / 경로", "현재 경로", "판정", "현재 기록 유지"];
        RestoreAppReview[] visible = [];
        var page = GridPage(en ? "App mapping" : "앱 연결", "restoreAppGrid", headings, filters, selected =>
        {
            visible = package.AppReview
            .Where(a => selected switch { 1 => a.Action == RestoreMappingAction.Conflict, 2 => a.Action == RestoreMappingAction.Match,
                3 => a.Action == RestoreMappingAction.Add, _ => true }).ToArray();
            return visible.Select(a => new[] { a.Name, a.ExplicitTarget is { } target
                    ? $"{target.Name} [{target.Category ?? (en ? "Uncategorized" : "미분류")}] | {target.Path ?? "-"}"
                    : a.BackupPath ?? "-", a.CurrentPath ?? "-",
                (en, a.Action) switch
                {
                    (false, RestoreMappingAction.Conflict) when a.CanResolvePath && a.ExplicitTarget is null => "실행 경로 충돌",
                    (true, RestoreMappingAction.Conflict) when a.CanResolvePath && a.ExplicitTarget is null => "Executable path conflict",
                    (false, RestoreMappingAction.Conflict) => "분류 연결 충돌",
                    (true, RestoreMappingAction.Conflict) => "Category mapping conflict",
                    (false, RestoreMappingAction.Add) => "새로 추가",
                    (true, RestoreMappingAction.Add) => "Added",
                    _ when a.ExplicitTarget is not null => en ? "User-selected link" : "사용자 지정 연결",
                    _ => en ? "Matched" : "연결됨"
                }, a.HasRetainedActivity ? (en ? "Yes" : "예") : (en ? "No" : "아니요") });
        }, package.AppReview.Any(a => a.Action == RestoreMappingAction.Conflict) ? 1 : 0);
        var grid = (DataGridView)page.Controls.Find("restoreAppGrid", true).Single();
        var layout = (TableLayoutPanel)grid.Parent!;
        layout.RowCount = 3;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var edit = new Button { Name = "resolveRestoreApp", AutoSize = true, Text = en ? "Choose backup app..." : "연결할 백업 앱 선택..." };
        layout.Controls.Add(edit, 0, 2);
        RestoreAppReview? Selected() => grid.CurrentCell is { RowIndex: var row } && row < visible.Length ? visible[row] : null;
        void UpdateSelection() => edit.Enabled = Selected()?.CanResolvePath == true;
        grid.SelectionChanged += (_, _) => UpdateSelection();
        ((ComboBox)page.Controls.Find("restoreAppGridFilter", true).Single()).SelectedIndexChanged += (_, _) => UpdateSelection();
        edit.Click += (_, _) =>
        {
            if (Selected() is not { CanResolvePath: true } app) return;
            var choices = package.BackupAppOptions.Where(a => (a.ReservedFor is null || a.ReservedFor == app.Id)
                && !package.Preparation.AppTargets.Any(pair => pair.Key != app.Id && pair.Value == a.Id)).ToArray();
            using var dialog = new RestoreAppTargetForm(app, choices, en);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedTarget is not { } chosen) return;
            AppSelection = (app.Id, chosen.Id);
            DialogResult = DialogResult.Retry;
        };
        UpdateSelection();
        return page;
    }

    private static TabPage SessionPage(KeepLaterLivePackage package, bool en, bool unresolved)
    {
        string[] headings = en ? ["Source", "Record type", "Original interval", "Last observation", "Retained interval"]
            : ["출처", "기록 종류", "원래 구간", "마지막 관측", "남길 구간"];
        string[] filters = en ? ["All", "Backup", "Current"] : ["전체", "백업", "현재"];
        return GridPage(unresolved ? (en ? "Unknown end time" : "종료 시각 미확정") : (en ? "Adjusted intervals" : "조정된 시간 구간"),
            unresolved ? "restoreOpenGrid" : "restoreIntervalGrid", headings, filters, selected => package.SessionReview
                .Where(s => s.Blocked == unresolved && (selected == 0 || s.FromBackup == (selected == 1)))
                .OrderBy(s => s.Start).ThenBy(s => s.Id)
                .Select(s => new[] { s.FromBackup ? (en ? "Backup" : "백업") : (en ? "Current" : "현재"),
                    (en, s.Table) switch { (false, "foreground_sessions") => "전경 앱", (false, "idle_sessions") => "유휴",
                        (false, "process_runtime_sessions") => "프로세스", (false, _) => "앱 실행", (true, "foreground_sessions") => "Foreground app",
                        (true, "idle_sessions") => "Idle", (true, "process_runtime_sessions") => "Process", _ => "App runtime" },
                    $"{Format(s.Start)} ~ {Format(s.End)}", Format(s.Last),
                    s.RetainedStart.HasValue ? $"{Format(s.RetainedStart)} ~ {Format(s.RetainedEnd)}"
                        : unresolved ? (en ? "Blocking" : "적용 차단") : (en ? "Not retained" : "제외") }));
    }

    private static TabPage GridPage(string title, string name, string[] headings, string[] filters,
        Func<int, IEnumerable<string[]>> selectRows, int initial = 0)
    {
        var page = new TabPage(title);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(6), ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var filter = new ComboBox { Name = name + "Filter", DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
        filter.Items.AddRange(filters);
        var grid = new DataGridView { Name = name, Dock = DockStyle.Fill, ReadOnly = true, VirtualMode = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        foreach (var heading in headings) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heading, SortMode = DataGridViewColumnSortMode.NotSortable });
        string[][] rows = [];
        grid.CellValueNeeded += (_, e) => e.Value = rows[e.RowIndex][e.ColumnIndex];
        grid.CellToolTipTextNeeded += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 0) e.ToolTipText = rows[e.RowIndex][e.ColumnIndex]; };
        filter.SelectedIndexChanged += (_, _) =>
        {
            grid.RowCount = 0;
            rows = selectRows(filter.SelectedIndex).ToArray();
            grid.RowCount = rows.Length;
        };
        layout.Controls.Add(filter, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        page.Controls.Add(layout);
        filter.SelectedIndex = initial;
        return page;
    }
}
