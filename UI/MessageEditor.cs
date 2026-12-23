namespace Chatbot.UI;

// An inline editor owns only the unsaved text; the conversation changes after successful generation.
internal sealed class MessageEditor : Panel
{
    private readonly TextBox input;
    private readonly ThemedScrollHost inputHost;
    private readonly Label? notice;
    private readonly ChatButton save;
    private readonly ChatButton cancel;
    private readonly string original;
    private bool available = true;

    internal MessageEditor(string prompt, bool rewind, Font actionFont, Func<string, Task> submit, Action cancelEdit)
    {
        original = prompt.Trim();
        BackColor = Theme.Bubble;
        input = new TextBox
        {
            Text = prompt, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None, BackColor = Theme.Bubble, ForeColor = Theme.Ink,
            AccessibleName = "Edit message"
        };
        save = new ChatButton("Save and resend", Glyph.None, primary: true)
        { Font = actionFont, BackColor = Theme.Bubble, CornerRadius = 8 };
        cancel = new ChatButton("Cancel", Glyph.None)
        { Font = actionFont, BackColor = Theme.Bubble, Surface = Theme.Canvas, CornerRadius = 8 };
        inputHost = new ThemedScrollHost(input, "Scroll original message") { Dock = DockStyle.None };
        Controls.Add(inputHost);
        if (rewind)
        {
            notice = new Label
            {
                Text = "Later messages will be removed after a successful reply.", Font = actionFont,
                ForeColor = Theme.Muted, BackColor = Theme.Bubble, UseMnemonic = false
            };
            Controls.Add(notice);
        }
        Controls.Add(save);
        Controls.Add(cancel);
        input.TextChanged += (_, _) => RefreshSave();
        save.Click += async (_, _) =>
        {
            if (save.Enabled) await submit(input.Text.Trim());
        };
        cancel.Click += (_, _) => cancelEdit();
        input.KeyDown += (_, e) =>
        {
            if (!available) return;
            if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                cancelEdit();
            }
            else if (e.KeyCode == Keys.Enter && e.Control)
            {
                e.SuppressKeyPress = true;
                if (save.Enabled) save.PerformClick();
            }
        };
        RefreshSave();
    }

    internal int ResizeEditor(int width)
    {
        int gap = LogicalToDeviceUnits(8);
        int y = LogicalToDeviceUnits(100);
        inputHost.Bounds = new Rectangle(0, 0, width, y);
        if (notice is not null)
        {
            y += gap;
            int height = TextRenderer.MeasureText(notice.Text, notice.Font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            notice.Bounds = new Rectangle(0, y, width, height);
            y += height;
        }
        y += gap;
        int saveWidth = TextRenderer.MeasureText(save.Text, save.Font).Width + LogicalToDeviceUnits(32);
        int cancelWidth = TextRenderer.MeasureText(cancel.Text, cancel.Font).Width + LogicalToDeviceUnits(32);
        int buttonHeight = LogicalToDeviceUnits(36);
        if (width >= saveWidth + cancelWidth + gap)
        {
            cancel.Bounds = new Rectangle(width - saveWidth - cancelWidth - gap, y, cancelWidth, buttonHeight);
            save.Bounds = new Rectangle(width - saveWidth, y, saveWidth, buttonHeight);
        }
        else
        {
            cancel.Bounds = new Rectangle(0, y, width, buttonHeight);
            y += buttonHeight + gap;
            save.Bounds = new Rectangle(0, y, width, buttonHeight);
        }
        return y + buttonHeight;
    }

    internal void FocusInput()
    {
        input.Focus();
        input.SelectionStart = input.TextLength;
        input.SelectionLength = 0;
    }

    internal void SetAvailable(bool enabled)
    {
        available = enabled;
        input.ReadOnly = !enabled;
        cancel.Enabled = enabled;
        RefreshSave();
    }

    private void RefreshSave() => save.Enabled = available && input.Text.Trim().Length > 0 && input.Text.Trim() != original;
}
