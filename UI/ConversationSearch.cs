namespace Chatbot.UI;

internal sealed class ConversationSearch : Panel
{
    private readonly TextBox input = new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        ForeColor = Theme.Ink,
        PlaceholderText = "Search chats",
        AccessibleName = "Search chats",
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = Padding.Empty
    };

    private readonly ChatButton clear = new("", Glyph.Close)
    {
        AccessibleName = "Clear search",
        BackColor = Color.White,
        Surface = Color.White,
        ForeColor = Theme.Muted,
        HoverSurface = Theme.Tile,
        CornerRadius = 7,
        Dock = DockStyle.Fill,
        Margin = Padding.Empty,
        Visible = false
    };

    internal string Query => input.Text.Trim();
    internal event EventHandler? QueryChanged;

    internal ConversationSearch()
    {
        BackColor = Theme.Sidebar;
        Dock = DockStyle.Fill;
        Margin = new Padding(9, 0, 9, 10);

        var surface = new RoundedSurface
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Sidebar,
            Surface = Color.White,
            Outline = Theme.Border,
            CornerRadius = 9,
            Padding = new Padding(6, 4, 4, 4)
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var search = new GlyphView
        {
            Glyph = Glyph.Search,
            Surface = Color.White,
            BackColor = Color.White,
            ForeColor = Theme.Muted,
            IconPadding = 2,
            CornerRadius = 0,
            Width = 25,
            Height = 25,
            Anchor = AnchorStyles.None,
            Margin = Padding.Empty,
            Cursor = Cursors.IBeam
        };
        search.Click += (_, _) => input.Focus();
        input.TextChanged += (_, _) =>
        {
            clear.Visible = input.TextLength > 0;
            QueryChanged?.Invoke(this, EventArgs.Empty);
        };
        input.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape || input.TextLength == 0) return;
            Clear();
            e.SuppressKeyPress = true;
        };
        clear.Click += (_, _) => { Clear(); input.Focus(); };
        layout.Controls.Add(search, 0, 0);
        layout.Controls.Add(input, 1, 0);
        layout.Controls.Add(clear, 2, 0);
        surface.Controls.Add(layout);
        Controls.Add(surface);
    }

    internal void Clear() => input.Clear();
}
