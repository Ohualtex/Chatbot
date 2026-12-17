namespace Chatbot.UI;

internal sealed class ConnectionForm : ThemedForm
{
    internal ConnectionForm(string model, string state, Func<Task> refresh, Func<string> getState)
    {
        Text = "Settings";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 230);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        var root = new TableLayoutPanel { ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, Padding = new Padding(20), Margin = Padding.Empty };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        root.Controls.Add(new Label { Text = "Local connection", AutoSize = true, ForeColor = Theme.Accent }, 0, 0);
        root.Controls.Add(new Label { Text = "Endpoint: http://127.0.0.1:11434", AutoSize = true }, 0, 1);
        root.Controls.Add(new Label { Text = $"Model: {model}", AutoSize = true }, 0, 2);
        var status = new Label { Text = state, AutoSize = true, ForeColor = Theme.Muted };
        root.Controls.Add(status, 0, 3);
        var button = new ChatButton("Refresh connection", Glyph.None, primary: true) { BackColor = Theme.Canvas, Dock = DockStyle.Fill, Margin = Padding.Empty };
        button.Click += async (_, _) =>
        {
            button.Enabled = false;
            status.Text = "Checking…";
            await refresh();
            if (IsDisposed) return;
            status.Text = getState();
            button.Enabled = true;
        };
        root.Controls.Add(button, 0, 4);
        Controls.Add(root);
    }
}
