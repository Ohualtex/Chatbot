namespace Chatbot.UI;

// Draw over the native gutter so scroll ranges, wheel forwarding, and content measurements stay native.
internal sealed class ThemedScrollHost : Panel
{
    private readonly Control viewport;
    private readonly ScrollableControl? panel;
    private readonly TextScrollWindow? textWindow;
    private readonly ScrollTrack track;
    private readonly bool horizontal;

    internal ThemedScrollHost(ScrollableControl viewport, string accessibleName)
        : this((Control)viewport, accessibleName, horizontal: false) { }

    internal ThemedScrollHost(TextBoxBase viewport, string accessibleName, bool horizontal = false)
        : this((Control)viewport, accessibleName, horizontal) { }

    private ThemedScrollHost(Control viewport, string accessibleName, bool horizontal)
    {
        this.viewport = viewport;
        this.horizontal = horizontal;
        panel = viewport as ScrollableControl;
        Dock = DockStyle.Fill;
        Margin = viewport.Margin;
        BackColor = viewport.BackColor;
        viewport.Dock = DockStyle.Fill;
        viewport.Margin = Padding.Empty;

        track = new ScrollTrack(this)
        {
            AccessibleName = accessibleName, Visible = false, BackColor = viewport.BackColor
        };
        Controls.Add(viewport);
        Controls.Add(track);
        track.BringToFront();

        viewport.ClientSizeChanged += (_, _) => RefreshTrack();
        viewport.Layout += (_, _) => RefreshTrack();
        viewport.VisibleChanged += (_, _) => RefreshTrack();
        viewport.Invalidated += (_, _) => track.Invalidate();
        viewport.MouseWheel += (_, _) => track.Invalidate();
        if (panel is not null)
            panel.Scroll += (_, _) => track.Invalidate();
        else
            textWindow = new TextScrollWindow(viewport, horizontal, RefreshTrack);
        RefreshTrack();
    }

    internal static void ScrollTo(ScrollableControl viewport, Point position)
    {
        viewport.AutoScrollPosition = position;
        if (viewport.Parent is ThemedScrollHost host) host.RefreshTrack();
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        RefreshTrack();
    }

    private ScrollRange ReadRange()
    {
        if (panel is null) return textWindow?.Read() ?? default;
        var scroll = panel.VerticalScroll;
        return new ScrollRange(-panel.AutoScrollPosition.Y, panel.ClientSize.Height,
            Math.Max(0, scroll.Maximum - scroll.LargeChange + 1));
    }

    private void MoveTo(int offset)
    {
        int value = Math.Clamp(offset, 0, ReadRange().Maximum);
        if (panel is not null)
            ScrollTo(panel, new Point(-panel.AutoScrollPosition.X, value));
        else
        {
            textWindow?.MoveTo(value);
            RefreshTrack();
        }
    }

    private int LineStep => viewport is TextBox ? 1 : LogicalToDeviceUnits(16);

    private void RefreshTrack()
    {
        if (IsDisposed || Disposing) return;
        int gutter = horizontal ? viewport.Height - viewport.ClientSize.Height : viewport.Width - viewport.ClientSize.Width;
        bool visible = viewport.Visible && (panel?.VerticalScroll.Visible ?? viewport.IsHandleCreated)
            && gutter > 0 && !SystemInformation.HighContrast;
        if (visible)
        {
            track.Bounds = horizontal
                ? new Rectangle(viewport.Left, viewport.Top + viewport.ClientSize.Height, viewport.ClientSize.Width, gutter)
                : new Rectangle(viewport.Left + viewport.ClientSize.Width, viewport.Top, gutter, viewport.ClientSize.Height);
            track.TabStop = ReadRange().Maximum > 0;
            track.Invalidate();
        }
        track.Visible = visible;
    }

    private sealed class ScrollTrack : Control
    {
        private static readonly Color IdleThumb = Color.FromArgb(167, 161, 198);
        private readonly ThemedScrollHost host;
        private int? grabOffset;
        private bool pointerFocused;

        internal ScrollTrack(ThemedScrollHost host)
        {
            this.host = host;
            AccessibleRole = AccessibleRole.ScrollBar;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }

        private bool Horizontal => host.horizontal;
        private int Inset => LogicalToDeviceUnits(4);
        private int AxisLength => Horizontal ? ClientSize.Width : ClientSize.Height;
        private int CrossLength => Horizontal ? ClientSize.Height : ClientSize.Width;
        private int TrackLength => Math.Max(0, AxisLength - 2 * Inset);
        private int Along(Point position) => Horizontal ? position.X : position.Y;

        private Rectangle ThumbBounds()
        {
            ScrollRange range = host.ReadRange();
            int length = TrackLength;
            if (range.Maximum == 0 || length == 0) return Rectangle.Empty;

            int thumbLength = Math.Clamp((int)Math.Round(length * (double)range.Page / (range.Page + (double)range.Maximum)),
                Math.Min(length, LogicalToDeviceUnits(24)), length);
            int offset = Math.Clamp(range.Offset, 0, range.Maximum);
            int start = Inset + (int)Math.Round((length - thumbLength) * (offset / (double)range.Maximum));
            int thickness = Math.Min(CrossLength, LogicalToDeviceUnits(6));
            int crossStart = (CrossLength - thickness) / 2;
            return Horizontal ? new Rectangle(start, crossStart, thumbLength, thickness)
                : new Rectangle(crossStart, start, thickness, thumbLength);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Rectangle thumb = ThumbBounds();
            if (thumb.IsEmpty) return;

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool hovering = ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color color = grabOffset.HasValue ? Theme.AccentPressed : hovering ? Theme.AccentHover : IdleThumb;
            using var fill = new SolidBrush(color);
            using var shape = Theme.Rounded(thumb, Math.Min(thumb.Width, thumb.Height) / 2f);
            e.Graphics.FillPath(fill, shape);
            if (Focused && !pointerFocused && ShowFocusCues && Width > 2 && Height > 2)
            {
                using var focus = new Pen(Theme.Accent);
                e.Graphics.DrawRectangle(focus, 1, 1, Width - 3, Height - 3);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            Rectangle thumb = ThumbBounds();
            if (thumb.IsEmpty) return;
            pointerFocused = true;
            if (host.viewport is not TextBoxBase || !host.viewport.Focused) Focus();

            int value = Along(e.Location);
            int start = Along(thumb.Location);
            int length = Horizontal ? thumb.Width : thumb.Height;
            if (value >= start && value < start + length)
            {
                grabOffset = value - start;
                Capture = true;
                Invalidate();
            }
            else
            {
                ScrollRange range = host.ReadRange();
                host.MoveTo(range.Offset + (value < start ? -range.Page : range.Page));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (grabOffset is not int grab) return;
            Rectangle thumb = ThumbBounds();
            if (thumb.IsEmpty) return;
            int travel = TrackLength - (Horizontal ? thumb.Width : thumb.Height);
            if (travel <= 0) return;

            double fraction = Math.Clamp((Along(e.Location) - Inset - grab) / (double)travel, 0, 1);
            host.MoveTo((int)Math.Round(fraction * host.ReadRange().Maximum));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            grabOffset = null;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) grabOffset = null;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { pointerFocused = false; base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Horizontal && (ModifierKeys & Keys.Shift) == 0)
                host.textWindow?.ForwardMouseWheel(e.Delta);
            else
            {
                ScrollRange range = host.ReadRange();
                int lines = SystemInformation.MouseWheelScrollLines;
                int step = lines < 0 ? range.Page : lines * host.LineStep;
                host.MoveTo(range.Offset - (int)Math.Round(e.Delta * (double)step / 120));
            }
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            base.OnMouseWheel(e);
        }

        private Keys PreviousKey => Horizontal ? Keys.Left : Keys.Up;
        private Keys NextKey => Horizontal ? Keys.Right : Keys.Down;

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            return key == PreviousKey || key == NextKey || key is Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End
                || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            pointerFocused = false;
            Invalidate();
            ScrollRange range = host.ReadRange();
            int? target = e.KeyCode switch
            {
                var key when key == PreviousKey => range.Offset - host.LineStep,
                var key when key == NextKey => range.Offset + host.LineStep,
                Keys.PageUp => range.Offset - range.Page,
                Keys.PageDown => range.Offset + range.Page,
                Keys.Home => 0,
                Keys.End => range.Maximum,
                _ => null
            };
            if (target is int value)
            {
                host.MoveTo(value);
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }
    }
}
