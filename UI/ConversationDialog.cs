namespace Chatbot.UI;

internal sealed class ConversationDialog : ThemedForm
{
    private readonly TextBox titleInput = new()
    {
        Dock = DockStyle.Top,
        MaxLength = 120,
        AccessibleName = "Conversation title"
    };

    internal string? NewTitle => string.IsNullOrWhiteSpace(titleInput.Text) ? null : titleInput.Text.Trim();

    internal ConversationDialog(string title, bool rename)
    {
        Text = rename ? "Rename conversation" : "Delete conversation";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 195);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;

        var layout = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Padding = new Padding(20), Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, rename ? 34 : 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        layout.Controls.Add(new Label
        {
            Text = rename ? "Conversation title" : "Delete this conversation?",
            AutoSize = true
        }, 0, 0);

        if (rename)
        {
            var editor = new Panel { Dock = DockStyle.Fill };
            titleInput.Text = title;
            editor.Controls.Add(titleInput);
            var hint = new Label { Text = "Leave empty to use the automatic title.", Dock = DockStyle.Bottom, Height = 27, ForeColor = Theme.Muted };
            editor.Controls.Add(hint);
            layout.Controls.Add(editor, 0, 1);
        }
        else
        {
            layout.Controls.Add(new Label { Text = title, AutoEllipsis = true, Dock = DockStyle.Fill, ForeColor = Theme.Muted }, 0, 1);
        }

        var cancel = new ChatButton("Cancel", Glyph.None) { Width = 120, Dock = DockStyle.Left, BackColor = Theme.Canvas, DialogResult = DialogResult.Cancel };
        var apply = new ChatButton(rename ? "Rename" : "Delete", Glyph.None, primary: true)
        {
            Width = 120,
            Dock = DockStyle.Right,
            BackColor = Theme.Canvas,
            DialogResult = DialogResult.OK
        };
        if (!rename)
        {
            apply.Surface = Theme.Error;
            apply.HoverSurface = ControlPaint.Dark(Theme.Error, 0.10f);
            apply.PressedSurface = ControlPaint.Dark(Theme.Error, 0.20f);
        }

        var actions = new Panel { Dock = DockStyle.Fill };
        actions.Controls.Add(cancel);
        actions.Controls.Add(apply);
        layout.Controls.Add(actions, 0, 2);
        Controls.Add(layout);
        AcceptButton = rename ? apply : cancel;
        CancelButton = cancel;
        Shown += (_, _) =>
        {
            if (rename) { titleInput.Focus(); titleInput.SelectAll(); }
            else cancel.Focus();
        };
    }
}
