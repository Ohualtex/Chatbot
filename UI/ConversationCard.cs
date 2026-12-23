namespace Chatbot.UI;

internal sealed class ConversationCard : Panel
{
    private const int MenuSize = 32;
    private const int IndicatorSize = 18;
    private const int IndicatorGap = 4;
    private readonly ChatButton select;
    private readonly ChatButton more;
    private readonly ChatButton? instructionMarker;
    private readonly ContextMenuStrip menu;
    private readonly ToolTip tooltips = new();
    private readonly Color restSurface;
    private readonly Color hoverSurface;
    private bool pressing;

    internal ConversationCard(string title, bool selected, bool hasSystemInstruction, Action open, ContextMenuStrip menu)
    {
        this.menu = menu;
        Height = 44;
        Margin = new Padding(0, 0, 0, 6);
        BackColor = Theme.Sidebar;
        restSurface = selected ? Theme.Selection : Theme.Sidebar;
        hoverSurface = selected ? ControlPaint.Light(Theme.Selection, .18f) : Theme.Tile;

        select = new ChatButton(title, Glyph.Chat)
        {
            Dock = DockStyle.Fill,
            AlignLeft = true,
            IconSize = 21,
            TrailingSpace = MenuSize + (hasSystemInstruction ? IndicatorSize + IndicatorGap : 0),
            AccessibleDescription = hasSystemInstruction ? "System instruction set" : null,
            TabIndex = 0
        };
        more = new ChatButton("", Glyph.More)
        {
            AccessibleName = $"More options for {title}",
            ForeColor = Theme.Muted,
            HoverSurface = Theme.Selection,
            PressedSurface = Theme.Bubble,
            CornerRadius = 8,
            IconSize = 21,
            TabIndex = 1
        };

        select.Click += (_, _) => open();
        select.ContextMenuStrip = more.ContextMenuStrip = menu;
        more.Click += (_, _) => menu.Show(more, new Point(more.Width, more.Height), ToolStripDropDownDirection.BelowLeft);
        tooltips.SetToolTip(more, "More options");

        Controls.Add(select);
        if (hasSystemInstruction)
        {
            instructionMarker = new ChatButton("", Glyph.Spark)
            {
                AccessibleName = "Open conversation with system instruction",
                ForeColor = Theme.Accent,
                IconSize = 14,
                CornerRadius = 0,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            instructionMarker.Click += (_, _) => open();
            instructionMarker.ContextMenuStrip = menu;
            tooltips.SetToolTip(instructionMarker, "System instruction set");
            Controls.Add(instructionMarker);
            instructionMarker.BringToFront();
            TrackPointer(instructionMarker);
        }
        Controls.Add(more);
        more.BringToFront();

        TrackPointer(this);
        TrackPointer(select);
        TrackPointer(more);
        select.MouseDown += (_, e) =>
        {
            pressing = e.Button == MouseButtons.Left;
            UpdateSurface(hovered: true);
        };
        select.MouseUp += (_, _) => ResetPress();
        select.MouseCaptureChanged += (_, _) =>
        {
            if (!select.Capture) ResetPress();
        };

        Resize += (_, _) => PositionActions();
        select.FontChanged += (_, _) => PositionActions();
        UpdateSurface(hovered: false);
        PositionActions();
    }

    private void TrackPointer(Control control)
    {
        control.MouseEnter += (_, _) => UpdateSurface(hovered: true);
        control.MouseLeave += (_, _) => UpdateSurface(ContainsPointer());
    }

    private bool ContainsPointer() => ClientRectangle.Contains(PointToClient(Cursor.Position));

    private void ResetPress()
    {
        pressing = false;
        UpdateSurface(ContainsPointer());
    }

    private void UpdateSurface(bool hovered)
    {
        Color color = hovered && pressing ? Theme.Bubble : hovered ? hoverSurface : restSurface;
        select.Surface = select.HoverSurface = select.PressedSurface = color;
        select.Invalidate();
        more.BackColor = more.Surface = color;
        more.Invalidate();
        if (instructionMarker is not null)
        {
            instructionMarker.BackColor = instructionMarker.Surface = instructionMarker.HoverSurface = instructionMarker.PressedSurface = color;
            instructionMarker.Invalidate();
        }
    }

    private void PositionActions()
    {
        int side = Math.Min(Height, LogicalToDeviceUnits(MenuSize));
        more.Bounds = new Rectangle(Math.Max(0, Width - side - LogicalToDeviceUnits(6)), (Height - side) / 2, side, side);
        if (instructionMarker is not null)
        {
            int size = LogicalToDeviceUnits(IndicatorSize);
            instructionMarker.Bounds = new Rectangle(more.Left - size - LogicalToDeviceUnits(IndicatorGap), (Height - size) / 2, size, size);
        }

        // Match ChatButton's title bounds so the full title is available only when it is clipped.
        int titleWidth = Width - LogicalToDeviceUnits(14 + select.IconSize + 10)
            - LogicalToDeviceUnits(14 + select.TrailingSpace);
        int textWidth = TextRenderer.MeasureText(select.Text, select.Font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        tooltips.SetToolTip(select, textWidth > titleWidth ? select.Text : null);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tooltips.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class ConversationMenuRenderer : ToolStripProfessionalRenderer
{
    internal ConversationMenuRenderer() : base(new MenuColors()) { RoundedEdges = !Theme.HighContrast; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (Theme.HighContrast)
            e.TextColor = !e.Item.Enabled ? SystemColors.GrayText
                : e.Item.Selected ? SystemColors.HighlightText : SystemColors.WindowText;
        base.OnRenderItemText(e);
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.HighContrast ? SystemColors.Window : Theme.Canvas;
        public override Color MenuBorder => Theme.HighContrast ? SystemColors.WindowText : Theme.Border;
        public override Color MenuItemSelected => Theme.HighContrast ? SystemColors.Highlight : Theme.Selection;
        public override Color MenuItemBorder => Theme.HighContrast ? SystemColors.Highlight : Theme.Selection;
        public override Color ImageMarginGradientBegin => Theme.HighContrast ? SystemColors.Window : Theme.Canvas;
        public override Color ImageMarginGradientMiddle => Theme.HighContrast ? SystemColors.Window : Theme.Canvas;
        public override Color ImageMarginGradientEnd => Theme.HighContrast ? SystemColors.Window : Theme.Canvas;
    }
}
