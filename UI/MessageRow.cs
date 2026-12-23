namespace Chatbot.UI;

internal sealed class MessageRow : Panel
{
    private readonly bool fromUser;
    private readonly RoundedSurface bubble;
    private readonly Control message;
    private readonly Label? status;
    private readonly GlyphView avatar;
    private readonly ChatButton? copy;
    private readonly ToolTip? copyTip;
    private readonly ChatButton? regenerate;
    private readonly ToolTip? regenerateTip;
    private readonly ChatButton? edit;
    private readonly ToolTip? editTip;
    private MessageEditor? editor;
    private Label? streamingPreview;
    private System.Windows.Forms.Timer? copyFeedback;
    private (int Width, int Dpi) measuredLayout;
    private bool layoutDirty = true;

    internal MessageRow(string text, bool fromUser, bool error = false, bool formatted = false, string? copyText = null, Func<Task>? regenerateAction = null, Action<MessageRow>? editAction = null, string? statusText = null, Font? statusFont = null)
    {
        this.fromUser = fromUser;
        BackColor = Theme.Canvas;
        Margin = new Padding(0, 0, 0, fromUser ? 16 : 24);
        bubble = new RoundedSurface { Surface = fromUser ? Theme.Bubble : Theme.Canvas, BackColor = Theme.Canvas, CornerRadius = 17 };
        message = formatted && !fromUser && !error ? new MarkdownDocumentView(text) : new Label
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
            IconPadding = 6,
            CornerRadius = 10
        };
        bubble.Controls.Add(message);
        if (!string.IsNullOrWhiteSpace(statusText))
        {
            status = new Label
            {
                Text = statusText, Font = statusFont ?? Font, ForeColor = Theme.Muted, BackColor = bubble.Surface,
                AutoSize = false, UseMnemonic = false, AccessibleName = "Response status"
            };
            bubble.Controls.Add(status);
        }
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
        if (editAction is not null)
        {
            edit = new ChatButton("", Glyph.Edit)
            {
                AccessibleName = "Edit message", BackColor = Theme.Canvas, Surface = Theme.Canvas,
                ForeColor = Theme.Muted, HoverSurface = Theme.Tile, PressedSurface = Theme.Selection,
                IconSize = 18, CornerRadius = 7
            };
            editTip = new ToolTip();
            editTip.SetToolTip(edit, "Edit message");
            edit.Click += (_, _) => editAction(this);
            Controls.Add(edit);
        }
    }

    internal void ResizeRow(int width)
    {
        var layout = (Width: width, Dpi: DeviceDpi);
        if (width <= 0 || (!layoutDirty && measuredLayout == layout)) return;
        SuspendLayout();
        Width = width;
        int avatarSize = LogicalToDeviceUnits(38);
        int gap = LogicalToDeviceUnits(14);
        int horizontalPadding = LogicalToDeviceUnits(fromUser ? 16 : 3);
        int verticalPadding = LogicalToDeviceUnits(fromUser ? 12 : 4);
        int available = width - avatarSize - gap;
        int limit = Math.Max(60, Math.Min(available, fromUser ? (int)(width * .80) : LogicalToDeviceUnits(790)));
        Control displayed = streamingPreview ?? message;
        int textWidth = Math.Max(30, limit - horizontalPadding * 2);
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
        Size measured = fromUser ? TextRenderer.MeasureText(displayed.Text, displayed.Font, new Size(textWidth, int.MaxValue), flags) : Size.Empty;
        int actual = editor is not null ? limit : fromUser ? Math.Min(limit, Math.Max(LogicalToDeviceUnits(75), measured.Width + horizontalPadding * 2 + 6)) : limit;
        int contentWidth = Math.Max(20, actual - horizontalPadding * 2);
        Size content = displayed is MarkdownDocumentView rich ? new Size(contentWidth, rich.MeasureHeight(contentWidth)) : TextRenderer.MeasureText(displayed.Text, displayed.Font, new Size(contentWidth, int.MaxValue), flags);
        int contentHeight = editor is not null ? editor.ResizeEditor(contentWidth) : Math.Max(displayed.Font.Height + 5, content.Height + 5);
        int statusGap = LogicalToDeviceUnits(6);
        int statusHeight = status is not null && streamingPreview is null
            ? TextRenderer.MeasureText(status.Text, status.Font, new Size(contentWidth, int.MaxValue), flags).Height
            : 0;
        int height = contentHeight + verticalPadding * 2 + (statusHeight > 0 ? statusGap + statusHeight : 0);
        int x = fromUser ? width - avatarSize - gap - actual : avatarSize + gap;
        bubble.Bounds = new Rectangle(Math.Max(0, x), 0, actual, height);
        var contentBounds = new Rectangle(horizontalPadding, verticalPadding, contentWidth, contentHeight);
        if (editor is not null) editor.Bounds = contentBounds;
        else displayed.Bounds = contentBounds;
        if (statusHeight > 0 && status is not null)
            status.Bounds = new Rectangle(horizontalPadding, contentBounds.Bottom + statusGap, contentWidth, statusHeight);
        // Short user messages center the avatar; long ones align it with the first text line.
        int avatarY = fromUser ? Math.Clamp((height - avatarSize) / 2, 0, LogicalToDeviceUnits(13)) : LogicalToDeviceUnits(1);
        avatar.Bounds = new Rectangle(fromUser ? width - avatarSize : 0, avatarY, avatarSize, avatarSize);
        Height = Math.Max(height, avatarSize + avatarY);
        if (editor is null && streamingPreview is null && (copy is not null || regenerate is not null || edit is not null))
        {
            int size = LogicalToDeviceUnits(30);
            int gapBetweenActions = LogicalToDeviceUnits(4);
            int actionY = Height + LogicalToDeviceUnits(3);
            int count = (copy is null ? 0 : 1) + (regenerate is null ? 0 : 1) + (edit is null ? 0 : 1);
            int actionX = fromUser ? bubble.Right - count * size - (count - 1) * gapBetweenActions : bubble.Left;
            foreach (var action in new[] { copy, regenerate, edit })
            {
                if (action is null) continue;
                action.Bounds = new Rectangle(Math.Max(0, actionX), actionY, size, size);
                actionX += size + gapBetweenActions;
            }
            Height = actionY + size;
        }
        measuredLayout = layout;
        layoutDirty = false;
        ResumeLayout();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        layoutDirty = true;
        base.OnFontChanged(e);
    }

    internal void ShowStreamingText(string text)
    {
        if (streamingPreview is null)
        {
            streamingPreview = new Label
            {
                Font = message.Font, ForeColor = Theme.Ink, BackColor = bubble.Surface,
                AutoSize = false, UseMnemonic = false, TextAlign = ContentAlignment.TopLeft
            };
            message.Visible = false;
            if (status is not null) status.Visible = false;
            if (copy is not null) copy.Visible = false;
            if (regenerate is not null) regenerate.Visible = false;
            bubble.Controls.Add(streamingPreview);
        }
        streamingPreview.Text = text;
        layoutDirty = true;
    }

    internal void HideStreamingText()
    {
        if (streamingPreview is null) return;
        streamingPreview.Dispose();
        streamingPreview = null;
        layoutDirty = true;
        message.Visible = true;
        if (status is not null) status.Visible = true;
        if (copy is not null) copy.Visible = true;
        if (regenerate is not null) regenerate.Visible = true;
    }

    internal void SetRegenerationEnabled(bool enabled)
    {
        if (regenerate is not null) regenerate.Enabled = enabled;
    }

    internal void SetEditingEnabled(bool canStart, bool canSubmit)
    {
        if (edit is not null) edit.Enabled = canStart;
        editor?.SetAvailable(canSubmit);
    }

    internal void BeginEdit(string prompt, bool rewind, Font actionFont, Func<string, Task> submit, Action cancel)
    {
        if (editor is not null) return;
        editor = new MessageEditor(prompt, rewind, actionFont, submit, cancel) { Font = message.Font };
        message.Visible = false;
        if (copy is not null) copy.Visible = false;
        if (edit is not null) edit.Visible = false;
        bubble.Controls.Add(editor);
        layoutDirty = true;
    }

    internal void FocusEditor() => editor?.FocusInput();

    internal void EndEdit()
    {
        if (editor is null) return;
        editor.Dispose();
        editor = null;
        layoutDirty = true;
        message.Visible = true;
        if (copy is not null) copy.Visible = true;
        if (edit is not null) edit.Visible = true;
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
            regenerateTip?.Dispose();
            editTip?.Dispose();
        }
        base.Dispose(disposing);
    }
}
