namespace Chatbot.UI;

internal sealed class CodeBlockView : Panel
{
    private readonly string source;
    private readonly string language;
    private readonly RoundedSurface frame;
    private readonly Label languageLabel;
    private readonly ChatButton copy;
    private readonly Panel separator;
    private readonly TranscriptRichTextBox code;
    private readonly ThemedScrollHost codeHost;
    private readonly ToolTip tooltip = new();
    private readonly Font headerFont = new("Segoe UI", 10f, FontStyle.Bold);
    private Font? codeFont;
    private System.Windows.Forms.Timer? feedbackTimer;
    private int longestLineWidth;

    internal CodeBlockView(string source, string language)
    {
        this.source = source;
        this.language = language;
        BackColor = Theme.Canvas;
        DoubleBuffered = true;
        frame = new RoundedSurface
        {
            Surface = Theme.Tile, Outline = Theme.Border, BackColor = Theme.Canvas, CornerRadius = 11,
            Dock = DockStyle.Fill
        };
        languageLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(language) ? "Code" : language,
            Font = headerFont, ForeColor = Theme.Muted, BackColor = Theme.Tile, AutoEllipsis = true,
            UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft
        };
        copy = new ChatButton("", Glyph.Copy)
        {
            AccessibleName = "Copy code", BackColor = Theme.Tile, Surface = Theme.Tile,
            HoverSurface = Theme.Selection, PressedSurface = Theme.Bubble, ForeColor = Theme.Muted,
            IconSize = 18, CornerRadius = 7, Enabled = source.Length > 0
        };
        tooltip.SetToolTip(copy, "Copy code");
        copy.Click += (_, _) => CopyCode();
        separator = new Panel { BackColor = Theme.Border };
        code = new TranscriptRichTextBox
        {
            ReadOnly = true, BorderStyle = BorderStyle.None, WordWrap = false,
            ScrollBars = RichTextBoxScrollBars.Horizontal, DetectUrls = false, TabStop = false,
            BackColor = Theme.Tile, ForeColor = Theme.Ink, Text = source, AccessibleName = "Code block"
        };
        frame.Controls.Add(languageLabel);
        frame.Controls.Add(copy);
        frame.Controls.Add(separator);
        codeHost = new ThemedScrollHost(code, "Scroll code horizontally", horizontal: true) { Dock = DockStyle.None };
        frame.Controls.Add(codeHost);
        Controls.Add(frame);
        UpdateCodeFont();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (code is not null) UpdateCodeFont();
    }

    private void UpdateCodeFont()
    {
        var previous = codeFont;
        codeFont = new Font("Consolas", Math.Max(10f, Font.Size - 2f));
        code.Font = codeFont;
        RefreshPalette();
        previous?.Dispose();
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.ExpandTabs | TextFormatFlags.SingleLine;
        longestLineWidth = source.Split('\n').Select(line => TextRenderer.MeasureText(line, code.Font,
            Size.Empty, flags).Width).DefaultIfEmpty(0).Max();
    }

    internal void RefreshPalette()
    {
        if (CodeSyntax.Supports(language))
            code.ReplaceFormattedText(CodeRtf.Render(source, language, code.Font.Size));
    }

    internal int MeasureHeight(int width)
    {
        int inset = LogicalToDeviceUnits(11);
        int headerHeight = LogicalToDeviceUnits(40);
        int iconSize = LogicalToDeviceUnits(30);
        int innerWidth = Math.Max(1, width - inset * 2);
        copy.Bounds = new Rectangle(Math.Max(inset, width - inset - iconSize), (headerHeight - iconSize) / 2, iconSize, iconSize);
        languageLabel.Bounds = new Rectangle(inset, 0, Math.Max(1, copy.Left - inset - 4), headerHeight);
        separator.Bounds = new Rectangle(inset, headerHeight, innerWidth, 1);
        int codeTop = headerHeight + inset;
        int codeHeight = Math.Max(1, source.Count(c => c == '\n') + 1) * code.Font.Height + LogicalToDeviceUnits(6);
        // A horizontal scroll bar is allowed for long lines; the transcript owns vertical scrolling.
        if (longestLineWidth + LogicalToDeviceUnits(4) > innerWidth)
            codeHeight += SystemInformation.HorizontalScrollBarHeight;
        codeHost.Bounds = new Rectangle(inset, codeTop, innerWidth, codeHeight);
        return codeTop + codeHeight + inset;
    }

    private void CopyCode()
    {
        if (source.Length == 0) return;
        try { Clipboard.SetText(source); }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            tooltip.Show("Clipboard is busy. Try again.", copy, 1500);
            return;
        }
        copy.Glyph = Glyph.Check;
        copy.ForeColor = Theme.Green;
        copy.AccessibleName = "Code copied";
        tooltip.SetToolTip(copy, "Copied");
        copy.Invalidate();
        if (feedbackTimer is null)
        {
            feedbackTimer = new System.Windows.Forms.Timer { Interval = 1400 };
            feedbackTimer.Tick += (_, _) =>
            {
                feedbackTimer.Stop();
                copy.Glyph = Glyph.Copy;
                copy.ForeColor = Theme.Muted;
                copy.AccessibleName = "Copy code";
                tooltip.SetToolTip(copy, "Copy code");
                copy.Invalidate();
            };
        }
        feedbackTimer.Stop();
        feedbackTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            feedbackTimer?.Dispose();
            tooltip.Dispose();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            codeFont?.Dispose();
            headerFont.Dispose();
        }
    }
}
