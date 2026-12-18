namespace Chatbot.UI;

internal sealed class SystemInstructionDialog : ThemedForm
{
    private readonly TextBox editor = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        ScrollBars = ScrollBars.Vertical,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Canvas,
        ForeColor = Theme.Ink,
        MaxLength = 4096,
        AccessibleName = "System instruction"
    };

    internal string Instruction => editor.Text.Trim();

    internal SystemInstructionDialog(string instruction)
    {
        Text = "System instruction";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 365);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill,
            Padding = new Padding(20), Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.Controls.Add(new Label
        {
            Text = "Set the assistant's role or behavior for this conversation. Leave blank to use the model default. Changes affect future requests, not previous messages.",
            Dock = DockStyle.Fill, ForeColor = Theme.Muted
        }, 0, 0);

        var surface = new RoundedSurface
        {
            Dock = DockStyle.Fill, Surface = Theme.Canvas, BackColor = Theme.Canvas,
            Outline = Theme.Border, Padding = new Padding(12), Margin = new Padding(0, 0, 0, 12)
        };
        editor.Text = instruction;
        surface.Controls.Add(editor);
        layout.Controls.Add(surface, 0, 1);

        var clear = new ChatButton("Clear", Glyph.None) { Dock = DockStyle.Left, Width = 104, BackColor = Theme.Canvas };
        clear.Click += (_, _) => { editor.Clear(); editor.Focus(); };
        var cancel = new ChatButton("Cancel", Glyph.None)
        {
            Dock = DockStyle.Right, Width = 112, BackColor = Theme.Canvas, DialogResult = DialogResult.Cancel
        };
        var apply = new ChatButton("Apply", Glyph.None, primary: true)
        {
            Dock = DockStyle.Right, Width = 112, BackColor = Theme.Canvas, DialogResult = DialogResult.OK
        };
        var actions = new Panel { Dock = DockStyle.Fill };
        actions.Controls.Add(clear);
        actions.Controls.Add(cancel);
        actions.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
        actions.Controls.Add(apply);
        layout.Controls.Add(actions, 0, 2);
        Controls.Add(layout);
        CancelButton = cancel;
        Shown += (_, _) => { editor.Focus(); editor.SelectionStart = editor.TextLength; };
    }
}
