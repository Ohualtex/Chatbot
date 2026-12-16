using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Chatbot.UI;

internal static class Theme
{
    internal static readonly Color Canvas = Color.FromArgb(249, 248, 252);
    internal static readonly Color Sidebar = Color.FromArgb(234, 236, 248);
    internal static readonly Color Border = Color.FromArgb(218, 218, 237);
    internal static readonly Color Ink = Color.FromArgb(26, 28, 52);
    internal static readonly Color Muted = Color.FromArgb(92, 96, 123);
    internal static readonly Color Accent = Color.FromArgb(108, 99, 217);
    internal static readonly Color AccentHover = Color.FromArgb(94, 86, 202);
    internal static readonly Color AccentPressed = Color.FromArgb(79, 72, 183);
    internal static readonly Color Selection = Color.FromArgb(215, 212, 249);
    internal static readonly Color Bubble = Color.FromArgb(225, 217, 251);
    internal static readonly Color Tile = Color.FromArgb(237, 234, 252);
    internal static readonly Color Green = Color.FromArgb(45, 135, 68);
    internal static readonly Color Error = Color.FromArgb(177, 56, 68);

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

internal enum Glyph { None, Spark, Chat, Plus, Gear, Send, Stop, Computer, User }

internal static class Glyphs
{
    internal static void Draw(Graphics graphics, Glyph glyph, Rectangle bounds, Color color)
    {
        if (glyph == Glyph.None) return;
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
                using (var spark = new GraphicsPath())
                {
                    spark.AddBezier(12, 1, 13.5f, 8, 16, 10.5f, 23, 12);
                    spark.AddBezier(23, 12, 16, 13.5f, 13.5f, 16, 12, 23);
                    spark.AddBezier(12, 23, 10.5f, 16, 8, 13.5f, 1, 12);
                    spark.AddBezier(1, 12, 8, 10.5f, 10.5f, 8, 12, 1);
                    spark.CloseFigure();
                    graphics.FillPath(brush, spark);
                }
                break;
            case Glyph.Chat:
                using (var bubble = Theme.Rounded(new RectangleF(3, 4, 18, 13), 3))
                    graphics.DrawPath(pen, bubble);
                graphics.DrawLines(pen, [new PointF(7, 17), new PointF(7, 21), new PointF(12, 17)]);
                break;
            case Glyph.Plus:
                graphics.DrawLine(pen, 12, 4, 12, 20);
                graphics.DrawLine(pen, 4, 12, 20, 12);
                break;
            case Glyph.Send:
                graphics.DrawPolygon(pen, [new PointF(3, 3), new PointF(21, 12), new PointF(3, 21), new PointF(7, 12)]);
                graphics.DrawLine(pen, 7, 12, 21, 12);
                break;
            case Glyph.Stop:
                using (var stop = Theme.Rounded(new RectangleF(5, 5, 14, 14), 2)) graphics.FillPath(brush, stop);
                break;
            case Glyph.Computer:
                graphics.DrawRectangle(pen, 3, 4, 18, 13);
                graphics.DrawLine(pen, 12, 17, 12, 20);
                graphics.DrawLine(pen, 7, 20, 17, 20);
                break;
            case Glyph.User:
                graphics.DrawEllipse(pen, 8, 3, 8, 8);
                graphics.DrawArc(pen, 4, 11, 16, 15, 180, 180);
                break;
            case Glyph.Gear:
                var points = Enumerable.Range(0, 32).Select(i =>
                {
                    double angle = i * Math.PI / 16;
                    float radius = i % 4 is 0 or 3 ? 8f : 10.5f;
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
        using var brush = new SolidBrush(fill);
        e.Graphics.FillPath(brush, shape);
        if (Focused && !pointerFocus && base.ShowFocusCues)
        {
            using var focus = new Pen(Theme.Accent, 1.5f);
            e.Graphics.DrawPath(focus, shape);
        }
        Color ink = Enabled ? ForeColor : Color.FromArgb(157, 151, 182);
        int iconSize = LogicalToDeviceUnits(22);
        int inset = LogicalToDeviceUnits(14);
        int gap = LogicalToDeviceUnits(10);
        bool hasText = !string.IsNullOrEmpty(Text);
        int width = hasText ? TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width : 0;
        int left = AlignLeft ? inset : Math.Max(inset, (Width - (Glyph == Glyph.None ? width : iconSize + (hasText ? gap + width : 0))) / 2);
        if (Glyph != Glyph.None)
        {
            if (!hasText) left = (Width - iconSize) / 2;
            Glyphs.Draw(e.Graphics, Glyph, new Rectangle(left, (Height - iconSize) / 2, iconSize, iconSize), ink);
            left += iconSize + gap;
        }
        if (hasText && Width > left + inset)
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width - left - inset, Height), ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}

internal sealed class GlyphView : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Glyph Glyph { get; init; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color Surface { get; init; } = Theme.Tile;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int CornerRadius { get; init; } = 10;
    internal GlyphView() => SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (Width < 2 || Height < 2) return;
        using var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), LogicalToDeviceUnits(CornerRadius));
        using var fill = new SolidBrush(Surface);
        e.Graphics.FillPath(fill, path);
        int pad = LogicalToDeviceUnits(7);
        Glyphs.Draw(e.Graphics, Glyph, Rectangle.Inflate(ClientRectangle, -pad, -pad), ForeColor);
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
        using var fill = new SolidBrush(Surface);
        e.Graphics.FillPath(fill, path);
        if (!Outline.IsEmpty)
        {
            using var outline = new Pen(Outline);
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
