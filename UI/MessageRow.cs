namespace Chatbot.UI;

internal sealed class MessageRow : Panel
{
    private readonly bool fromUser;
    private readonly RoundedSurface bubble;
    private readonly Control message;
    private readonly GlyphView avatar;
    private readonly ChatButton? copy;
    private readonly ToolTip? copyTip;
    private readonly ChatButton? regenerate;
    private readonly ToolTip? regenerateTip;
    private System.Windows.Forms.Timer? copyFeedback;

    internal MessageRow(string text, bool fromUser, bool error = false, bool formatted = false, string? copyText = null, Func<Task>? regenerateAction = null)
    {
        this.fromUser = fromUser;
        BackColor = Theme.Canvas;
        Margin = new Padding(0, 0, 0, fromUser ? 30 : 23);
        bubble = new RoundedSurface { Surface = fromUser ? Theme.Bubble : Theme.Canvas, BackColor = Theme.Canvas, CornerRadius = 17 };
        message = formatted && !fromUser && !error ? new MarkdownView(text) : new Label
        {
            Text = text,
            ForeColor = error ? Theme.Error : Theme.Ink,
            BackColor = bubble.Surface,
            AutoSize = false,
            UseMnemonic = false,
            TextAlign = ContentAlignment.TopLeft
        };
        avatar = new GlyphView
        {
            Glyph = fromUser ? Glyph.User : Glyph.Spark,
            ForeColor = fromUser ? Theme.Ink : Theme.Accent,
            BackColor = Theme.Canvas,
            Surface = Theme.Tile,
            IconPadding = fromUser ? 6 : 7,
            CornerRadius = 10
        };
        bubble.Controls.Add(message);
        Controls.Add(bubble);
        Controls.Add(avatar);
        if (!string.IsNullOrWhiteSpace(copyText))
        {
            copy = new ChatButton("", Glyph.Copy)
            {
                AccessibleName = "Copy message", BackColor = Theme.Canvas, Surface = Theme.Canvas,
                ForeColor = Theme.Muted, HoverSurface = Theme.Tile, PressedSurface = Theme.Selection,
                IconSize = 18, CornerRadius = 7
            };
            copyTip = new ToolTip();
            copyTip.SetToolTip(copy, "Copy message");
            copy.Click += (_, _) => CopyMessage(copyText);
            Controls.Add(copy);
        }
        if (regenerateAction is not null)
        {
            regenerate = new ChatButton("", Glyph.Regenerate)
            {
                AccessibleName = "Regenerate response", BackColor = Theme.Canvas, Surface = Theme.Canvas,
                ForeColor = Theme.Muted, HoverSurface = Theme.Tile, PressedSurface = Theme.Selection,
                IconSize = 18, CornerRadius = 7
            };
            regenerateTip = new ToolTip();
            regenerateTip.SetToolTip(regenerate, "Regenerate response");
            regenerate.Click += async (_, _) => await regenerateAction();
            Controls.Add(regenerate);
        }
    }

    internal void ResizeRow(int width)
    {
        if (width <= 0) return;
        SuspendLayout();
        Width = width;
        int avatarSize = LogicalToDeviceUnits(fromUser ? 38 : 48);
        int gap = LogicalToDeviceUnits(fromUser ? 14 : 20);
        int horizontalPadding = LogicalToDeviceUnits(fromUser ? 18 : 3);
        int verticalPadding = LogicalToDeviceUnits(fromUser ? 16 : 4);
        int available = width - avatarSize - gap;
        int limit = Math.Max(60, Math.Min(available, fromUser ? (int)(width * .80) : LogicalToDeviceUnits(790)));
        int textWidth = Math.Max(30, limit - horizontalPadding * 2);
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
        Size measured = fromUser ? TextRenderer.MeasureText(message.Text, message.Font, new Size(textWidth, int.MaxValue), flags) : Size.Empty;
        int actual = fromUser ? Math.Min(limit, Math.Max(LogicalToDeviceUnits(75), measured.Width + horizontalPadding * 2 + 6)) : limit;
        int contentWidth = Math.Max(20, actual - horizontalPadding * 2);
        Size content = message is MarkdownView rich ? new Size(contentWidth, rich.MeasureHeight(contentWidth)) : TextRenderer.MeasureText(message.Text, message.Font, new Size(contentWidth, int.MaxValue), flags);
        int contentHeight = Math.Max(message.Font.Height + 5, content.Height + 5);
        int height = contentHeight + verticalPadding * 2;
        int x = fromUser ? width - avatarSize - gap - actual : avatarSize + gap;
        bubble.Bounds = new Rectangle(Math.Max(0, x), 0, actual, height);
        message.Bounds = new Rectangle(horizontalPadding, verticalPadding, contentWidth, contentHeight);
        // Short user messages center the avatar; long ones align it with the first text line.
        int avatarY = fromUser ? Math.Clamp((height - avatarSize) / 2, 0, LogicalToDeviceUnits(13)) : LogicalToDeviceUnits(1);
        avatar.Bounds = new Rectangle(fromUser ? width - avatarSize : 0, avatarY, avatarSize, avatarSize);
        Height = Math.Max(height, avatarSize + avatarY);
        if (copy is not null || regenerate is not null)
        {
            int size = LogicalToDeviceUnits(30);
            int gapBetweenActions = LogicalToDeviceUnits(4);
            int actionY = Height + LogicalToDeviceUnits(3);
            int count = (copy is null ? 0 : 1) + (regenerate is null ? 0 : 1);
            int actionX = fromUser ? bubble.Right - count * size - (count - 1) * gapBetweenActions : bubble.Left;
            foreach (var action in new[] { copy, regenerate })
            {
                if (action is null) continue;
                action.Bounds = new Rectangle(Math.Max(0, actionX), actionY, size, size);
                actionX += size + gapBetweenActions;
            }
            Height = actionY + size;
        }
        ResumeLayout();
    }

    internal void SetRegenerationEnabled(bool enabled)
    {
        if (regenerate is not null) regenerate.Enabled = enabled;
    }

    private void CopyMessage(string text)
    {
        if (copy is null || copyTip is null) return;
        try
        {
            // Copy the source text, not the rendered RichTextBox or a status annotation.
            Clipboard.SetText(text);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            copyTip.Show("Clipboard is busy. Try again.", copy, 1500);
            return;
        }

        copy.Glyph = Glyph.Check;
        copy.ForeColor = Theme.Green;
        copy.AccessibleName = "Message copied";
        copyTip.SetToolTip(copy, "Copied");
        copy.Invalidate();
        if (copyFeedback is null)
        {
            copyFeedback = new System.Windows.Forms.Timer { Interval = 1400 };
            copyFeedback.Tick += (_, _) =>
            {
                copyFeedback.Stop();
                copy.Glyph = Glyph.Copy;
                copy.ForeColor = Theme.Muted;
                copy.AccessibleName = "Copy message";
                copyTip.SetToolTip(copy, "Copy message");
                copy.Invalidate();
            };
        }
        copyFeedback.Stop();
        copyFeedback.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            copyFeedback?.Dispose();
            copyTip?.Dispose();
        }
        base.Dispose(disposing);
    }
}
