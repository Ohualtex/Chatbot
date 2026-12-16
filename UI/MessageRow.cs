namespace Chatbot.UI;

internal sealed class MessageRow : Panel
{
    private readonly bool fromUser;
    private readonly RoundedSurface bubble;
    private readonly Label message;
    private readonly GlyphView avatar;

    internal MessageRow(string text, bool fromUser, bool error = false)
    {
        this.fromUser = fromUser;
        BackColor = Theme.Canvas;
        Margin = new Padding(0, 0, 0, 18);
        bubble = new RoundedSurface { Surface = fromUser ? Theme.Bubble : Theme.Canvas, BackColor = Theme.Canvas, CornerRadius = 15 };
        message = new Label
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
            IconPadding = fromUser ? 7 : 4,
            CornerRadius = 10
        };
        bubble.Controls.Add(message);
        Controls.Add(bubble);
        Controls.Add(avatar);
    }

    internal void ResizeRow(int width)
    {
        if (width <= 0) return;
        SuspendLayout();
        Width = width;
        int avatarSize = LogicalToDeviceUnits(42);
        int gap = LogicalToDeviceUnits(12);
        int padding = LogicalToDeviceUnits(fromUser ? 14 : 3);
        int limit = Math.Max(60, Math.Min(width - avatarSize - gap, fromUser ? (int)(width * .80) : width - avatarSize - gap));
        int textWidth = Math.Max(30, limit - padding * 2);
        Size measured = TextRenderer.MeasureText(message.Text, message.Font, new Size(textWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        int actual = fromUser ? Math.Min(limit, Math.Max(75, measured.Width + padding * 2 + 6)) : limit;
        int contentWidth = Math.Max(20, actual - padding * 2);
        Size content = TextRenderer.MeasureText(message.Text, message.Font, new Size(contentWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        int contentHeight = Math.Max(message.Font.Height + 5, content.Height + 5);
        int height = contentHeight + padding * 2;
        int x = fromUser ? width - avatarSize - gap - actual : avatarSize + gap;
        bubble.Bounds = new Rectangle(Math.Max(0, x), 0, actual, height);
        message.Bounds = new Rectangle(padding, padding, contentWidth, contentHeight);
        avatar.Bounds = new Rectangle(fromUser ? width - avatarSize : 0, 3, avatarSize, avatarSize);
        Height = Math.Max(height, avatarSize + 3);
        ResumeLayout();
    }
}
