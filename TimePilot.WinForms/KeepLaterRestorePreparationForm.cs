using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

internal sealed class KeepLaterRestorePreparationForm : Form
{
    private KeepLaterRestorePreparation plan;
    private readonly bool english;
    private readonly TextBox details = new();
    private readonly Button build = new() { Name = "createRestoreWorkspace", AutoSize = true };
    private readonly TextBox status = new() { Name = "restoreWorkspaceStatus", Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
    private readonly Func<KeepLaterRestorePreparation, CancellationToken, IProgress<RestoreWorkspaceState>, Task<string>>? builder;
    private CancellationTokenSource? cancellation;
    private ComboBox choice = null!;

    internal KeepLaterRestorePreparationForm(KeepLaterRestorePreparation preparation, UiLanguage language,
        Func<KeepLaterRestorePreparation, CancellationToken, IProgress<RestoreWorkspaceState>, Task<string>>? builder = null)
    {
        plan = preparation;
        this.builder = builder;
        english = language == UiLanguage.English;
        Text = english ? "Restore preparation: no data changes" : "복원 적용 준비: 데이터 변경 없음";
        Name = nameof(KeepLaterRestorePreparationForm);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(940, 640);
        MinimumSize = new Size(880, 560);
        ShowIcon = false;
        ShowInTaskbar = false;
        MinimizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, builder is null ? 0 : 66));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = builder is not null
            ? (english ? "Frozen snapshot review. Only a separate safety backup and result DB can be created. Current recording has resumed; this is not permission to replace live data."
                : "확보한 스냅샷을 점검합니다. 별도 안전 백업과 결과 DB만 생성할 수 있습니다. 현재 기록은 재개되었으며 실제 데이터 교체 승인이 아닙니다.") : english
            ? "Preparation only. This checks mapping candidates and unresolved policies, not a validated output database. No restore, backup or settings save runs here."
            : "적용 준비 점검만 수행합니다. 연결 후보와 미해결 정책을 확인하며 완성된 복원 DB는 만들지 않습니다. 복원·백업·설정 저장은 실행하지 않습니다." }, 0, 0);
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        options.Controls.Add(new Label { AutoSize = true, Text = english ? "Settings in proposed plan" : "계획의 설정 기준", Margin = new Padding(0, 6, 8, 0) });
        choice = new ComboBox { Name = "restoreSettingsChoice", DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
        choice.Items.AddRange(english ? new object[] { "Not selected", "Keep current settings", "Use backup settings (validation pending)" }
            : new object[] { "미선택", "현재 설정 유지", "백업 설정 사용 (검증 미완료)" });
        choice.SelectedIndex = (int)plan.SettingsChoice;
        choice.SelectedIndexChanged += (_, _) => { plan = plan.WithSettingsChoice((RestoreSettingsChoice)choice.SelectedIndex); RefreshDetails(); };
        options.Controls.Add(choice);
        layout.Controls.Add(options, 0, 1);
        details.Name = "restorePreparationDetails";
        details.Dock = DockStyle.Fill;
        details.Multiline = true;
        details.ReadOnly = true;
        details.ScrollBars = ScrollBars.Both;
        details.WordWrap = false;
        layout.Controls.Add(details, 0, 2);
        status.Visible = builder is not null;
        layout.Controls.Add(status, 0, 3);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var close = new Button { Name = "closePreparation", Text = english ? "Close" : "닫기", Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
        footer.Controls.Add(close);
        if (builder is not null)
        {
            build.Text = english ? "Create verification result..." : "검증용 결과 만들기...";
            build.Click += async (_, _) => await BuildWorkspaceAsync(() => CenteredMessageDialog.Show(this,
                english ? "Create a separate result and safety ZIP from these snapshots? They contain private activity data. The running database will not be replaced."
                    : "이 스냅샷으로 별도 결과와 안전 백업 ZIP을 만들까요? 개인 활동 데이터가 포함됩니다. 사용 중인 DB는 교체하지 않습니다.",
                Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK);
            footer.Controls.Add(build);
        }
        layout.Controls.Add(footer, 0, 4);
        Controls.Add(layout);
        AcceptButton = close;
        CancelButton = close;
        ActiveControl = close;
        RefreshDetails();
        FormClosing += (_, e) =>
        {
            if (cancellation is null) return;
            e.Cancel = true;
            cancellation.Cancel();
            status.Text = english ? "Cancellation requested. Waiting for the current stage to finish..." : "취소 요청됨. 현재 단계가 끝날 때까지 기다리는 중...";
        };
    }

    internal async Task BuildWorkspaceAsync(Func<bool> confirm)
    {
        if (builder is null || cancellation is not null || plan.HasUnresolvedIssues || !confirm()) return;
        using var tokenSource = new CancellationTokenSource();
        cancellation = tokenSource;
        build.Enabled = false;
        choice.Enabled = false;
        var completed = false;
        try
        {
            status.Text = english ? "Creating verification workspace..." : "검증 작업 폴더 생성 중...";
            var progress = new Progress<RestoreWorkspaceState>(state =>
            {
                if (!IsDisposed && cancellation == tokenSource && !tokenSource.IsCancellationRequested)
                    status.Text = (english, state) switch
                    {
                        (false, RestoreWorkspaceState.Preparing) => "스냅샷과 설정 검증 중...",
                        (false, RestoreWorkspaceState.SafetyVerified) => "안전 백업 검증 완료. 결과 DB 생성·검증 중...",
                        (false, RestoreWorkspaceState.Ready) => "결과 검증 완료...",
                        _ => state.ToString()
                    };
            });
            var path = await builder(plan, tokenSource.Token, progress);
            status.Text = english ? $"Verification completed. Live data was not replaced.\r\n{path}"
                : $"검증 완료. 실제 데이터는 교체하지 않았습니다.\r\n{path}";
            completed = true;
        }
        catch (OperationCanceledException ex) { status.Text = (english ? "Cancelled; live data was not replaced." : "취소됨. 실제 데이터는 교체하지 않았습니다.") + "\r\n" + ex.Data["RestoreWorkspacePath"]; }
        catch (Exception ex) { status.Text = (english ? "Verification failed: " : "검증 실패: ") + ex.Message + "\r\n" + ex.Data["RestoreWorkspacePath"]; }
        finally
        {
            cancellation = null;
            choice.Enabled = !completed;
            build.Enabled = !completed && !plan.HasUnresolvedIssues;
        }
    }

    private void RefreshDetails()
    {
        build.Enabled = builder is not null && cancellation is null && !plan.HasUnresolvedIssues;
        var lines = new List<string>
        {
            english ? $"Unresolved issues: {plan.Blockers.Count} (no apply action in this phase)" : $"미해결 차단 사유: {plan.Blockers.Count}개 (이 단계는 적용 불가)",
            $"Policy: {KeepLaterRestorePreparation.PolicyVersion}",
            $"Plan SHA-256: {plan.PlanSha256}",
            $"Backup snapshot SHA-256: {plan.BackupSha256}",
            $"Current snapshot SHA-256: {plan.CurrentSha256}", "",
            english ? "Blocking reasons" : "차단 사유"
        };
        lines.AddRange(plan.Blockers.Select(b => "- " + Describe(b)));
        lines.Add(english ? "Warnings" : "주의 사항");
        lines.AddRange(plan.Warnings.Select(w => "- " + Describe(w)));
        lines.Add("");
        lines.Add(english ? "Record candidates (not durations or an executable selection)" : "기록 후보 (시간 합산이나 실행 가능한 선택 목록 아님)");
        foreach (var row in plan.Records)
            lines.Add(english ? $"{row.Table}: backup before={row.BackupBefore}, current after={row.CurrentAtOrAfter}, current before replaced={row.CurrentBeforeReplaced}, backup after omitted={row.BackupAtOrAfterOmitted}"
                : $"{row.Table}: 백업 이전={row.BackupBefore}, 현재 이후={row.CurrentAtOrAfter}, 현재 이전 대체={row.CurrentBeforeReplaced}, 백업 이후 제외={row.BackupAtOrAfterOmitted}");
        lines.Add(english ? "Current category -> backup-base identity candidates" : "현재 분류 → 백업 기준 연결 후보");
        lines.AddRange(plan.Categories.Select(c => $"{c.CurrentId} {c.Name} → {c.TargetKey ?? "?"} [{c.Action}]"));
        lines.Add(english ? "Current app -> backup-base identity candidates" : "현재 앱 → 백업 기준 연결 후보");
        lines.AddRange(plan.Apps.Select(a => $"{a.CurrentId} {a.Name} → {a.TargetKey ?? "?"} [{a.Action}]"));
        details.Text = string.Join("\r\n", lines);
    }

    private string Describe(string code) => (english, code) switch
    {
        (false, "reference-unconfirmed") => "백업 기준 시각을 확정할 수 없음",
        (false, "backup-after-reference") => "백업에 기준 시각 이후 관측이 있어 처리 정책 필요",
        (false, "crossing-sessions") => "경계를 걸치는 세션 처리 필요 (자동 분할/제외하지 않음)",
        (false, "open-sessions") => "진행 중 세션 처리 필요 (관측을 정상 종료로 바꾸지 않음)",
        (false, "invalid-records") => "비정상 기록 검토 필요",
        (false, "missing-record-schema") => "필수 기록 테이블/시간 열 누락",
        (false, "settings-choice-required") => "설정 기준 선택 필요",
        (false, "backup-settings-missing") => "백업 설정 파일 없음",
        (false, "backup-settings-unvalidated") => "백업 설정의 내용/PC 종속 옵션 검증 미완료",
        (false, "snapshot-hash-missing") => "입력 스냅샷 해시 없음",
        (false, "identity-schema-unavailable") => "앱/분류 스키마를 읽을 수 없음",
        (false, "category-identity-conflict") => "분류 식별 충돌 (자동 병합하지 않음)",
        (false, "app-category-unmapped") => "앱의 분류 연결을 결정할 수 없음",
        (false, "app-path-conflict") => "같은 프로세스명의 실행 경로 충돌",
        (false, "user-category-conflict") => "현재 사용자 지정 분류와 백업 지정 충돌 (승인 정책 필요)",
        (false, "category-color-backup-priority") => "동일 분류 색상은 백업 우선 후보 (실제 변경 없음)",
        (false, "app-category-backup-priority") => "동일 앱의 비사용자 지정 분류는 백업 우선 후보",
        (false, "app-path-unknown") => "앱 경로가 없어 프로세스명만으로 연결하는 후보 있음",
        _ => code.Replace('-', ' ')
    };
}
