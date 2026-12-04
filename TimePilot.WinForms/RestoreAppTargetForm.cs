using TimePilot.WinForms.KYS24;

namespace TimePilot.WinForms;

internal sealed class RestoreAppTargetForm : Form
{
    private readonly ComboBox targets = new() { Name = "backupAppTargets", Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    internal RestoreBackupAppOption? SelectedTarget => (targets.SelectedItem as Choice)?.Option;

    internal RestoreAppTargetForm(RestoreAppReview app, IEnumerable<RestoreBackupAppOption> options, bool en)
    {
        Text = en ? "Choose backup app" : "연결할 백업 앱 선택";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(670, 220);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = en ? $"Current app: {app.Name}\n{app.CurrentPath}"
            : $"현재 앱: {app.Name}\n{app.CurrentPath}" }, 0, 0);
        layout.Controls.Add(targets, 0, 1);
        var detail = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };
        layout.Controls.Add(detail, 0, 2);
        foreach (var option in options.OrderByDescending(o => o.Id == app.DefaultTarget).ThenBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase))
            targets.Items.Add(new Choice(option, option.Id == app.DefaultTarget
                ? (en ? $"{option.Name} (same-name candidate)" : $"{option.Name} (같은 이름 후보)") : option.Name));
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var cancel = new Button { Text = en ? "Cancel" : "취소", DialogResult = DialogResult.Cancel, AutoSize = true };
        var confirm = new Button { Text = en ? "Recalculate with this app" : "이 앱으로 다시 계산", DialogResult = DialogResult.OK, AutoSize = true, Enabled = false };
        targets.SelectedIndexChanged += (_, _) =>
        {
            var option = SelectedTarget;
            confirm.Enabled = option is not null;
            detail.Text = option is null ? "" : en
                ? $"Backup path: {option.Path ?? "-"}\r\nBackup category: {option.Category ?? "Uncategorized"}"
                : $"백업 경로: {option.Path ?? "-"}\r\n백업 분류: {option.Category ?? "미분류"}";
        };
        footer.Controls.Add(cancel);
        footer.Controls.Add(confirm);
        layout.Controls.Add(footer, 0, 3);
        Controls.Add(layout);
        CancelButton = cancel;
        AcceptButton = cancel;
    }

    private sealed record Choice(RestoreBackupAppOption Option, string Label)
    {
        public override string ToString() => Label;
    }
}
