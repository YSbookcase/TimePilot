using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

internal sealed class KeepLaterLiveReviewForm : Form
{
    internal KeepLaterLiveReviewForm(KeepLaterLivePackage package, UiLanguage language)
    {
        var en = language == UiLanguage.English;
        Text = en ? "Confirm keep-later restore" : "이후 기록 유지 복원 확인";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(850, 580);
        MinimumSize = new Size(850, 580);
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new(SizeType.Absolute, 60));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Absolute, 48));
        layout.RowStyles.Add(new(SizeType.Absolute, 40));
        var plan = package.Preparation;
        var blocked = plan.HasUnresolvedIssues;
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = blocked
            ? (en ? "This restore cannot be applied. No database was replaced and no safety backup ZIP was created. Close this window to resume recording."
                : "이 복원은 적용할 수 없습니다. DB를 교체하거나 안전 백업 ZIP을 만들지 않았습니다. 창을 닫으면 기록을 재개합니다.") : en
            ? "Recording is paused until you apply or cancel. This replaces the database, not just a preview. Current settings are kept. A verified safety backup has been created."
            : "적용하거나 취소할 때까지 기록이 중지됩니다. 미리보기가 아니라 실제 DB를 교체합니다. 현재 설정은 유지하며 검증된 안전 백업을 생성했습니다." }, 0, 0);
        var lines = new List<string>
        {
            en ? $"Cutoff: {plan.ReferenceAt:O}" : $"백업 기준 시각: {plan.ReferenceAt:O}",
            en ? $"Boundary-adjusted/observed-end sessions: {package.AdjustedSessions}" : $"경계 조정·관측 종료 처리 세션: {package.AdjustedSessions}개",
            en ? $"Backup records at/after cutoff omitted: {package.OmittedBackupRecords}" : $"기준 시각 이후 백업 기록 제외: {package.OmittedBackupRecords}개",
            en ? "Crossing sessions retain only the selected side. Open backup sessions end at their last confirmed observation, not an assumed normal exit. Unobserved open sessions block restore."
                : "경계를 가로지르는 세션은 선택된 쪽 구간만 남깁니다. 진행 중 백업 세션은 마지막 관측까지만 남기며 정상 종료로 가정하지 않습니다. 마지막 관측이 없는 세션은 차단합니다.",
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
        if (!blocked) lines.Add("\r\n" + (en ? "Safety backup: " : "안전 백업: ") + package.SafetyPath);
        var details = new TextBox { Name = "liveRestoreDetails", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = true, Text = string.Join("\r\n", lines) };
        layout.Controls.Add(details, 0, 1);
        var consent = new CheckBox { Name = "confirmKeepLaterPolicy", Dock = DockStyle.Fill, Enabled = !blocked, Text = en
            ? "I understand the boundary/metadata policy and approve replacing this paused database."
            : "경계·앱 분류 정보 처리 규칙을 확인했으며 현재 중지된 DB 교체에 동의합니다." };
        layout.Controls.Add(consent, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var cancel = new Button { AutoSize = true, Text = blocked ? (en ? "Close" : "닫기") : (en ? "Cancel" : "취소"), DialogResult = DialogResult.Cancel };
        var apply = new Button { Name = "applyKeepLaterRestore", AutoSize = true, Text = en ? "Apply restore" : "복원 적용", Enabled = false, DialogResult = DialogResult.OK };
        consent.CheckedChanged += (_, _) => apply.Enabled = consent.Checked && !plan.HasUnresolvedIssues && File.Exists(package.ResultPath);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(apply);
        layout.Controls.Add(buttons, 0, 3);
        Controls.Add(layout);
        AcceptButton = cancel;
        CancelButton = cancel;
        Shown += (_, _) => cancel.Focus();
    }
}
