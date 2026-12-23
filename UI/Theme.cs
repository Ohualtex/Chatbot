using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Chatbot.UI;

internal static class Theme
{
    internal static readonly Color Caption = Color.FromArgb(214, 225, 248);
    internal static readonly Color InactiveCaption = Color.FromArgb(231, 235, 247);
    internal static readonly Color CaptionBorder = Color.FromArgb(164, 180, 211);
    internal static readonly Color Canvas = Color.FromArgb(254, 252, 254);
    internal static readonly Color Sidebar = Color.FromArgb(235, 238, 249);
    internal static readonly Color Border = Color.FromArgb(218, 218, 237);
    internal static readonly Color Ink = Color.FromArgb(26, 28, 52);
    internal static readonly Color Muted = Color.FromArgb(92, 96, 123);
    internal static readonly Color Accent = Color.FromArgb(109, 117, 231);
    internal static readonly Color AccentHover = Color.FromArgb(95, 103, 218);
    internal static readonly Color AccentPressed = Color.FromArgb(83, 90, 198);
    internal static readonly Color Selection = Color.FromArgb(216, 215, 249);
    internal static readonly Color Bubble = Color.FromArgb(226, 219, 253);
    internal static readonly Color Tile = Color.FromArgb(237, 234, 252);
    internal static readonly Color Green = Color.FromArgb(45, 135, 68);
    internal static readonly Color Error = Color.FromArgb(177, 56, 68);
    internal static readonly Color SyntaxKeyword = Color.FromArgb(102, 67, 177);
    internal static readonly Color SyntaxString = Color.FromArgb(35, 116, 83);
    internal static readonly Color SyntaxComment = Color.FromArgb(94, 99, 121);
    internal static readonly Color SyntaxNumber = Color.FromArgb(155, 81, 27);
    internal static readonly Color SyntaxVariable = Color.FromArgb(43, 96, 161);

    internal static bool HighContrast => SystemInformation.HighContrast;

    internal static Color SystemSurface(Color color)
    {
        if (color.IsEmpty || color.IsSystemColor || color == Color.Transparent) return color;
        if (color == Selection || color == Accent || color == AccentHover || color == AccentPressed)
            return SystemColors.Highlight;
        if (color == Border || color == Muted) return SystemColors.WindowText;
        if (color == Tile || color == Sidebar) return SystemColors.Control;
        return SystemColors.Window;
    }

    internal static Color SystemInk(Color surface) => surface == SystemColors.Highlight ? SystemColors.HighlightText
        : surface == SystemColors.Control ? SystemColors.ControlText : SystemColors.WindowText;

    internal static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0) { path.AddRectangle(bounds); return path; }
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal enum Glyph { None, Spark, Chat, Plus, Gear, Send, Stop, Computer, User, Llama, Chevron, More, Search, Close, Copy, Check, Regenerate, Edit, Back }

internal static class Glyphs
{
    // The same rounded sparkle is used for navigation, assistant avatars and the application icon.
    private static GraphicsPath CreateSpark()
    {
        var path = new GraphicsPath(FillMode.Alternate);
        AddContour(1f);
        AddContour(.34f);
        return path;

        void AddContour(float scale)
        {
            path.StartFigure();
            for (int quadrant = 0; quadrant < 4; quadrant++)
            {
                PointF At(float x, float y)
                {
                    x = (x - 12) * scale;
                    y = (y - 12) * scale;
                    return quadrant switch
                    {
                        0 => new PointF(12 + x, 12 + y),
                        1 => new PointF(12 - y, 12 + x),
                        2 => new PointF(12 - x, 12 - y),
                        _ => new PointF(12 + y, 12 - x)
                    };
                }
                path.AddBezier(At(12, .8f), At(12.6f, .8f), At(13, 2f), At(13.5f, 4f));
                path.AddBezier(At(13.5f, 4f), At(14.8f, 8.4f), At(16.9f, 9.3f), At(20.8f, 10.4f));
                path.AddBezier(At(20.8f, 10.4f), At(22.5f, 10.8f), At(23.2f, 11.4f), At(23.2f, 12));
            }
            path.CloseFigure();
        }
    }

    internal static void Draw(Graphics graphics, Glyph glyph, Rectangle bounds, Color color)
    {
        if (glyph == Glyph.None || bounds.Width <= 0 || bounds.Height <= 0) return;
        var saved = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float size = Math.Min(bounds.Width, bounds.Height);
        graphics.TranslateTransform(bounds.X + (bounds.Width - size) / 2f, bounds.Y + (bounds.Height - size) / 2f);
        graphics.ScaleTransform(size / 24f, size / 24f);
        using var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var brush = new SolidBrush(color);
        switch (glyph)
        {
            case Glyph.Spark:
                using (var spark = CreateSpark())
                using (var gradient = new LinearGradientBrush(new RectangleF(0, 0, 24, 24), ControlPaint.Light(color, .32f), color, 45f))
                    graphics.FillPath(gradient, spark);
                break;
            case Glyph.Chat:
                using (var chat = new GraphicsPath())
                {
                    chat.AddLine(7, 3.5f, 17, 3.5f);
                    chat.AddBezier(17, 3.5f, 20, 3.5f, 21, 5, 21, 7);
                    chat.AddLine(21, 7, 21, 13);
                    chat.AddBezier(21, 13, 21, 15.5f, 19.5f, 17, 17, 17);
                    chat.AddLines([new PointF(17, 17), new PointF(12, 17), new PointF(7, 21), new PointF(7, 17)]);
                    chat.AddBezier(7, 17, 4.5f, 17, 3, 15.5f, 3, 13);
                    chat.AddLine(3, 13, 3, 7);
                    chat.AddBezier(3, 7, 3, 5, 4.5f, 3.5f, 7, 3.5f);
                    chat.CloseFigure();
                    graphics.DrawPath(pen, chat);
                }
                break;
            case Glyph.Llama:
                // A soft, woolly outline with tall ears and a compact, friendly face.
                using (var llama = new GraphicsPath())
                {
                    llama.AddLine(5, 23, 5, 19.4f);
                    llama.AddBezier(5, 19.4f, 3.6f, 18.4f, 3.6f, 16.3f, 4.8f, 15.3f);
                    llama.AddBezier(4.8f, 15.3f, 2.9f, 14.4f, 2.8f, 11.9f, 4.7f, 10.9f);
                    llama.AddBezier(4.7f, 10.9f, 3.4f, 9.1f, 4.4f, 7.2f, 6.4f, 6.6f);
                    llama.AddBezier(6.4f, 6.6f, 5.8f, 4.7f, 5.9f, 1.2f, 7.7f, 1.2f);
                    llama.AddBezier(7.7f, 1.2f, 9.2f, 1.1f, 9.8f, 4.1f, 9.9f, 5.9f);
                    llama.AddBezier(9.9f, 5.9f, 11.3f, 5.4f, 12.7f, 5.4f, 14.1f, 5.9f);
                    llama.AddBezier(14.1f, 5.9f, 14.2f, 4.1f, 14.8f, 1.1f, 16.3f, 1.2f);
                    llama.AddBezier(16.3f, 1.2f, 18.1f, 1.2f, 18.2f, 4.7f, 17.6f, 6.6f);
                    llama.AddBezier(17.6f, 6.6f, 19.6f, 7.2f, 20.6f, 9.1f, 19.3f, 10.9f);
                    llama.AddBezier(19.3f, 10.9f, 21.2f, 11.9f, 21.1f, 14.4f, 19.2f, 15.3f);
                    llama.AddBezier(19.2f, 15.3f, 20.4f, 16.3f, 20.4f, 18.4f, 19, 19.4f);
                    llama.AddLine(19, 19.4f, 19, 23);
                    graphics.DrawPath(pen, llama);
                }
                graphics.FillEllipse(brush, 8.5f, 10.1f, 1.6f, 1.9f);
                graphics.FillEllipse(brush, 13.9f, 10.1f, 1.6f, 1.9f);
                graphics.DrawLines(pen, [new PointF(11, 12.7f), new PointF(12, 13.5f), new PointF(13, 12.7f)]);
                graphics.DrawArc(pen, 10, 13.1f, 4, 3.0f, 8, 164);
                break;
            case Glyph.Search:
                graphics.DrawEllipse(pen, 3.5f, 3.5f, 12, 12);
                graphics.DrawLine(pen, 14, 14, 20.5f, 20.5f);
                break;
            case Glyph.Close:
                graphics.DrawLine(pen, 7, 7, 17, 17);
                graphics.DrawLine(pen, 17, 7, 7, 17);
                break;
            case Glyph.Copy:
                using (var front = Theme.Rounded(new RectangleF(8, 8, 13, 13), 2))
                    graphics.DrawPath(pen, front);
                graphics.DrawLines(pen, [new PointF(16, 5), new PointF(16, 3), new PointF(4, 3), new PointF(3, 4), new PointF(3, 15), new PointF(5, 16)]);
                break;
            case Glyph.Edit:
                graphics.DrawPolygon(pen, [new PointF(4, 15.5f), new PointF(16.5f, 3), new PointF(21, 7.5f), new PointF(8.5f, 20), new PointF(3, 21)]);
                graphics.DrawLine(pen, 13.5f, 6, 18, 10.5f);
                break;
            case Glyph.Regenerate:
                graphics.DrawArc(pen, 4, 4, 16, 16, -48, 300);
                graphics.DrawLines(pen, [new PointF(20, 3), new PointF(20, 10), new PointF(13, 10)]);
                break;
            case Glyph.Check:
                graphics.DrawLines(pen, [new PointF(5, 12), new PointF(10, 17), new PointF(20, 7)]);
                break;
            case Glyph.More:
                graphics.FillEllipse(brush, 4, 10.5f, 3, 3);
                graphics.FillEllipse(brush, 10.5f, 10.5f, 3, 3);
                graphics.FillEllipse(brush, 17, 10.5f, 3, 3);
                break;
            case Glyph.Back:
                graphics.DrawLines(pen, [new PointF(12, 5), new PointF(5, 12), new PointF(12, 19)]);
                graphics.DrawLine(pen, 5, 12, 20, 12);
                break;
            case Glyph.Chevron:
                graphics.DrawLines(pen, [new PointF(5, 9), new PointF(12, 16), new PointF(19, 9)]);
                break;
            case Glyph.Plus:
                graphics.DrawLine(pen, 12, 4, 12, 20);
                graphics.DrawLine(pen, 4, 12, 20, 12);
                break;
            case Glyph.Send:
                graphics.DrawPolygon(pen, [new PointF(2.5f, 3), new PointF(22, 12), new PointF(2.5f, 21), new PointF(7, 12)]);
                graphics.DrawLine(pen, 7, 12, 21, 12);
                break;
            case Glyph.Stop:
                using (var stop = Theme.Rounded(new RectangleF(4.5f, 4.5f, 15, 15), 2.2f)) graphics.FillPath(brush, stop);
                break;
            case Glyph.Computer:
                graphics.DrawRectangle(pen, 3, 4, 18, 13);
                graphics.DrawLine(pen, 12, 17, 12, 20);
                graphics.DrawLine(pen, 7, 20, 17, 20);
                break;
            case Glyph.User:
                graphics.DrawEllipse(pen, 8, 2.8f, 8, 8);
                graphics.DrawBezier(pen, 4, 21, 4, 11.5f, 20, 11.5f, 20, 21);
                break;
            case Glyph.Gear:
                var points = Enumerable.Range(0, 32).Select(i =>
                {
                    double angle = i * Math.PI / 16;
                    float radius = i % 4 is 0 or 3 ? 7.8f : 10.7f;
                    return new PointF(12 + radius * (float)Math.Cos(angle), 12 + radius * (float)Math.Sin(angle));
                }).ToArray();
                graphics.DrawPolygon(pen, points);
                graphics.DrawEllipse(pen, 8.5f, 8.5f, 7, 7);
                break;
        }
        graphics.Restore(saved);
    }
}

internal sealed class ChatButton : Button
{
    private const int ContentInset = 14;
    private const int IconGap = 10;
    private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    private bool hovering;
    private bool pressing;
    private bool pointerFocus;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Glyph Glyph { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color Surface { get; set; } = Theme.Sidebar;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color HoverSurface { get; set; } = Theme.Selection;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color PressedSurface { get; set; } = Theme.Bubble;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool AlignLeft { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int CornerRadius { get; set; } = 10;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int TrailingSpace { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int IconSize { get; init; } = 25;

    internal ChatButton(string text, Glyph glyph, bool primary = false)
    {
        Text = text;
        AccessibleName = text;
        Glyph = glyph;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        ForeColor = primary ? Color.White : Theme.Ink;
        BackColor = Theme.Sidebar;
        if (primary)
        {
            Surface = Theme.Accent;
            HoverSurface = Theme.AccentHover;
            PressedSurface = Theme.AccentPressed;
        }
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        Cursor = Cursors.Hand;
        Height = 44;
    }

    internal int MeasureLabelWidth()
    {
        int icon = Glyph == Glyph.None ? 0 : LogicalToDeviceUnits(IconSize + IconGap);
        return MeasureTextWidth() + icon + 2 * LogicalToDeviceUnits(ContentInset + TrailingSpace + 2);
    }

    private int MeasureTextWidth() => TextRenderer.MeasureText(Text, Font, Size.Empty, TextFlags).Width;

    protected override bool ShowFocusCues => false;
    public override void NotifyDefault(bool value) => base.NotifyDefault(false);
    protected override void OnMouseEnter(EventArgs e) { hovering = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovering = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pointerFocus = true; pressing = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressing = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnMouseCaptureChanged(EventArgs e) { pressing = false; Invalidate(); base.OnMouseCaptureChanged(e); }
    protected override void OnGotFocus(EventArgs e) { pointerFocus = MouseButtons != MouseButtons.None; Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { pressing = false; Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e) { pointerFocus = false; pressing = e.KeyCode == Keys.Space; Invalidate(); base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { pressing = false; Invalidate(); base.OnKeyUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { hovering = pressing = false; Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (Width < 2 || Height < 2) return;
        using var shape = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), LogicalToDeviceUnits(CornerRadius));
        Color fill = !Enabled ? Theme.Tile : pressing && hovering ? PressedSurface : hovering ? HoverSurface : Surface;
        bool contrast = Theme.HighContrast;
        if (contrast)
        {
            bool accented = Enabled && (hovering || Surface == Theme.Accent || Surface == Theme.Selection || Surface == Theme.Error);
            fill = accented ? SystemColors.Highlight : SystemColors.Control;
        }
        using var brush = new SolidBrush(fill);
        e.Graphics.FillPath(brush, shape);
        if (contrast)
        {
            using var edge = new Pen(Enabled ? Theme.SystemInk(fill) : SystemColors.GrayText);
            e.Graphics.DrawPath(edge, shape);
        }
        if (Focused && !pointerFocus && base.ShowFocusCues)
        {
            using var focus = new Pen(contrast ? Theme.SystemInk(fill) : Theme.Accent, 1.5f);
            if (contrast && Width > 8 && Height > 8)
                e.Graphics.DrawRectangle(focus, 3, 3, Width - 7, Height - 7);
            else
                e.Graphics.DrawPath(focus, shape);
        }
        Color ink = contrast
            ? (Enabled ? Theme.SystemInk(fill) : SystemColors.GrayText)
            : (Enabled ? ForeColor : Color.FromArgb(157, 151, 182));
        int iconSize = LogicalToDeviceUnits(IconSize);
        int inset = LogicalToDeviceUnits(ContentInset);
        int gap = LogicalToDeviceUnits(IconGap);
        bool hasText = !string.IsNullOrEmpty(Text);
        int width = hasText ? MeasureTextWidth() : 0;
        int left = AlignLeft ? inset : Math.Max(inset, (Width - (Glyph == Glyph.None ? width : iconSize + (hasText ? gap + width : 0))) / 2);
        if (Glyph != Glyph.None)
        {
            if (!hasText) left = (Width - iconSize) / 2;
            Glyphs.Draw(e.Graphics, Glyph, new Rectangle(left, (Height - iconSize) / 2, iconSize, iconSize), ink);
            left += iconSize + gap;
        }
        int right = inset + LogicalToDeviceUnits(TrailingSpace);
        if (hasText && Width > left + right)
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width - left - right, Height), ink,
                TextFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class GlyphView : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Glyph Glyph { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color Surface { get; init; } = Theme.Tile;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int CornerRadius { get; init; } = 10;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int IconPadding { get; init; } = 5;
    internal GlyphView() => SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (Width < 2 || Height < 2) return;
        using var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), LogicalToDeviceUnits(CornerRadius));
        bool contrast = Theme.HighContrast;
        Color background = contrast ? Theme.SystemSurface(Surface) : Surface;
        using var fill = new SolidBrush(background);
        e.Graphics.FillPath(fill, path);
        int pad = LogicalToDeviceUnits(IconPadding);
        Glyphs.Draw(e.Graphics, Glyph, Rectangle.Inflate(ClientRectangle, -pad, -pad),
            contrast ? Theme.SystemInk(background) : ForeColor);
    }
}

internal sealed class RoundedSurface : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color Surface { get; set; } = Theme.Canvas;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color Outline { get; init; } = Color.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int CornerRadius { get; init; } = 15;
    internal RoundedSurface() => SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (Width < 2 || Height < 2) return;
        using var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), LogicalToDeviceUnits(CornerRadius));
        bool contrast = Theme.HighContrast;
        Color background = contrast ? Theme.SystemSurface(Surface) : Surface;
        using var fill = new SolidBrush(background);
        e.Graphics.FillPath(fill, path);
        if (!Outline.IsEmpty || (contrast && Surface == Theme.Bubble))
        {
            using var outline = new Pen(contrast ? Theme.SystemInk(background) : Outline);
            e.Graphics.DrawPath(outline, path);
        }
    }
}

internal sealed class BufferedFlowPanel : FlowLayoutPanel
{
    internal BufferedFlowPanel() => DoubleBuffered = true;
}

internal sealed class BufferedScrollPanel : Panel
{
    internal BufferedScrollPanel() => DoubleBuffered = true;
}
