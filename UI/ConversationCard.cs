namespace Chatbot.UI;

internal sealed class ConversationCard : Panel
{
    private readonly ChatButton select;
    private readonly ChatButton more;
    private readonly ContextMenuStrip menu;

    internal ConversationCard(string title, bool selected, Action open, ContextMenuStrip menu)
    {
        this.menu = menu;
        Height = 44;
        Margin = new Padding(0, 0, 0, 8);
        BackColor = Theme.Sidebar;
        Color surface = selected ? Theme.Selection : Theme.Sidebar;

        select = new ChatButton(title, Glyph.Chat)
        {
            Dock = DockStyle.Fill,
            AlignLeft = true,
            Surface = surface,
            TrailingSpace = 32,
            TabIndex = 0
        };
        more = new ChatButton("", Glyph.More)
        {
            AccessibleName = $"More options for {title}",
            ForeColor = Theme.Muted,
            BackColor = surface,
            Surface = surface,
            HoverSurface = selected ? Theme.Bubble : Theme.Selection,
            CornerRadius = 8,
            TabIndex = 1
        };

        select.Click += (_, _) => open();
        select.ContextMenuStrip = more.ContextMenuStrip = menu;
        more.Click += (_, _) => menu.Show(more, new Point(0, more.Height));
        select.MouseEnter += (_, _) => MatchMenuSurface(select.HoverSurface);
        select.MouseLeave += (_, _) => MatchMenuSurface(surface);
        select.MouseDown += (_, _) => MatchMenuSurface(select.PressedSurface);
        select.MouseUp += (_, _) => MatchMenuSurface(select.HoverSurface);
        select.MouseCaptureChanged += (_, _) =>
            MatchMenuSurface(select.ClientRectangle.Contains(select.PointToClient(Cursor.Position)) ? select.HoverSurface : surface);

        Controls.Add(select);
        Controls.Add(more);
        more.BringToFront();
        Resize += (_, _) => PositionMenu();
        PositionMenu();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) menu.Dispose();
        base.Dispose(disposing);
    }

    private void PositionMenu()
    {
        int side = Math.Min(Height, LogicalToDeviceUnits(32));
        more.Bounds = new Rectangle(Math.Max(0, Width - side - LogicalToDeviceUnits(6)), (Height - side) / 2, side, side);
    }

    private void MatchMenuSurface(Color surface)
    {
        more.BackColor = more.Surface = surface;
        more.Invalidate();
    }
}

internal sealed class ConversationMenuRenderer : ToolStripProfessionalRenderer
{
    internal ConversationMenuRenderer() : base(new MenuColors()) { RoundedEdges = true; }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Canvas;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemSelected => Theme.Selection;
        public override Color MenuItemBorder => Theme.Selection;
        public override Color ImageMarginGradientBegin => Theme.Canvas;
        public override Color ImageMarginGradientMiddle => Theme.Canvas;
        public override Color ImageMarginGradientEnd => Theme.Canvas;
    }
}
