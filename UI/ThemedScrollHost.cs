namespace Chatbot.UI;

// Draw over the native gutter so scroll ranges, wheel forwarding, and content measurements stay native.
internal sealed class ThemedScrollHost : Panel
{
    private readonly ScrollableControl viewport;
    private readonly VerticalTrack track;

    internal ThemedScrollHost(ScrollableControl viewport, string accessibleName)
    {
        this.viewport = viewport;
        Dock = DockStyle.Fill;
        Margin = viewport.Margin;
        BackColor = viewport.BackColor;
        viewport.Margin = Padding.Empty;

        track = new VerticalTrack(viewport)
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
        viewport.Scroll += (_, _) => track.Invalidate();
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

    private void RefreshTrack()
    {
        int gutter = viewport.Width - viewport.ClientSize.Width;
        bool visible = viewport.Visible && viewport.VerticalScroll.Visible && gutter > 0 && !SystemInformation.HighContrast;
        if (visible)
        {
            track.Bounds = new Rectangle(viewport.Left + viewport.ClientSize.Width, viewport.Top,
                gutter, viewport.ClientSize.Height);
            track.Invalidate();
        }
        track.Visible = visible;
    }

    private sealed class VerticalTrack : Control
    {
        private static readonly Color IdleThumb = Color.FromArgb(167, 161, 198);
        private readonly ScrollableControl viewport;
        private int? grabOffset;

        internal VerticalTrack(ScrollableControl viewport)
        {
            this.viewport = viewport;
            AccessibleRole = AccessibleRole.ScrollBar;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }

        private int MaximumOffset =>
            Math.Max(0, viewport.VerticalScroll.Maximum - viewport.VerticalScroll.LargeChange + 1);
        private int Offset => -viewport.AutoScrollPosition.Y;
        private int Inset => LogicalToDeviceUnits(4);
        private int TrackHeight => Math.Max(0, ClientSize.Height - 2 * Inset);

        private Rectangle ThumbBounds()
        {
            int range = MaximumOffset;
            int length = TrackHeight;
            if (range == 0 || length == 0) return Rectangle.Empty;

            int page = viewport.ClientSize.Height;
            int thumbHeight = Math.Clamp((int)Math.Round(length * (double)page / (page + (double)range)),
                Math.Min(length, LogicalToDeviceUnits(24)), length);
            int y = Inset + (int)Math.Round((length - thumbHeight) * (Math.Min(Offset, range) / (double)range));
            int width = Math.Min(ClientSize.Width, LogicalToDeviceUnits(6));
            return new Rectangle((ClientSize.Width - width) / 2, y, width, thumbHeight);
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
            using var shape = Theme.Rounded(thumb, thumb.Width / 2f);
            e.Graphics.FillPath(fill, shape);
            if (Focused && ShowFocusCues && Width > 2 && Height > 2)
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
            Focus();
            if (e.Y >= thumb.Top && e.Y < thumb.Bottom)
            {
                grabOffset = e.Y - thumb.Top;
                Capture = true;
                Invalidate();
            }
            else
            {
                int page = viewport.ClientSize.Height;
                MoveTo(Offset + (e.Y < thumb.Top ? -page : page));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (grabOffset is not int grab) return;
            int travel = TrackHeight - ThumbBounds().Height;
            if (travel <= 0) return;

            double fraction = Math.Clamp((e.Y - Inset - grab) / (double)travel, 0, 1);
            MoveTo((int)Math.Round(fraction * MaximumOffset));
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
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int lines = SystemInformation.MouseWheelScrollLines;
            int step = lines < 0 ? viewport.ClientSize.Height : lines * LogicalToDeviceUnits(16);
            MoveTo(Offset - (int)Math.Round(e.Delta * (double)step / 120));
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End ||
            base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int page = viewport.ClientSize.Height;
            int line = LogicalToDeviceUnits(16);
            int? target = e.KeyCode switch
            {
                Keys.Up => Offset - line,
                Keys.Down => Offset + line,
                Keys.PageUp => Offset - page,
                Keys.PageDown => Offset + page,
                Keys.Home => 0,
                Keys.End => MaximumOffset,
                _ => null
            };
            if (target is int value)
            {
                MoveTo(value);
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        private void MoveTo(int offset)
        {
            ScrollTo(viewport, new Point(-viewport.AutoScrollPosition.X, Math.Clamp(offset, 0, MaximumOffset)));
        }
    }
}
