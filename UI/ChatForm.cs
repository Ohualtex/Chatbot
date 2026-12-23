using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.UI;

internal sealed class ChatForm : ThemedForm
{
    private readonly ChatService service;
    private readonly OpenAiService openAi;
    private readonly AnthropicService anthropic;
    private readonly GeminiService gemini;
    private readonly HistoryStore history;
    private readonly WindowPlacementStore? placement;
    private readonly Panel workspace = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Canvas };
    private TableLayoutPanel? conversationView;
    private SettingsPage? settingsPage;
    private const int DefaultSidebarWidth = 300;
    private const int MinimumSidebarWidth = 264;
    private int preferredSidebarWidth = DefaultSidebarWidth;
    private FormWindowState lastRestorableState = FormWindowState.Normal;
    private readonly System.Windows.Forms.Timer historyTimer = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer streamTimer = new() { Interval = 75 };
    private readonly System.Text.StringBuilder liveText = new();
    private readonly Dictionary<ChatTurn, MessageRow> assistantRows = [];
    private ChatTurn? streamingTurn;
    private int displayedLength;
    private bool historyReady;
    private static readonly Color ProviderSurface = Color.FromArgb(228, 238, 254);
    private readonly GlyphView providerIcon = new() { Glyph = Glyph.Llama, Surface = ProviderSurface, BackColor = ProviderSurface, ForeColor = Theme.Ink, IconPadding = 1, CornerRadius = 0 };
    private readonly Label providerLabel = new() { Text = "Ollama • Local", TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, BackColor = ProviderSurface, ForeColor = Theme.Ink };
    private readonly CancellationTokenSource lifetime = new();
    private readonly List<ChatConversation> conversations = [];
    private readonly HashSet<string> installedModels = new(StringComparer.OrdinalIgnoreCase);
    private readonly Font uiFont = new("Segoe UI", 13f);
    private readonly Font brandFont = new("Segoe UI", 19f, FontStyle.Bold);
    private readonly Font messageFont = new("Segoe UI", 15.5f);
    private readonly Font smallFont = new("Segoe UI", 11f);
    private readonly ConversationSearch chatSearch = new();
    private readonly BufferedFlowPanel chatList = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Sidebar, Margin = Padding.Empty };
    private readonly BufferedScrollPanel transcript = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Canvas, Margin = Padding.Empty, Padding = new Padding(12, 20, 12, 8) };
    private readonly ComboBox modelPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, FlatStyle = FlatStyle.Flat, ItemHeight = 26, BackColor = Color.White, ForeColor = Theme.Ink, Margin = Padding.Empty };
    private readonly Label cloudModelDisplay = new() { TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.White, ForeColor = Theme.Ink, Padding = new Padding(8, 0, 0, 0), Visible = false, AutoEllipsis = true, AccessibleName = "Cloud model" };
    private readonly Label connection = new() { Text = "● Checking…", TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Theme.Muted };
    private readonly Label footer = new() { Text = "Local model • Messages stay on this device", Dock = DockStyle.Fill, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = new Padding(5, 0, 0, 0) };
    private readonly TextBox input = new() { Multiline = true, AcceptsReturn = true, BorderStyle = BorderStyle.None, BackColor = Theme.Canvas, ForeColor = Theme.Ink, Dock = DockStyle.Fill, ScrollBars = ScrollBars.None, Margin = Padding.Empty, AccessibleName = "Message" };
    private readonly Label hint = new() { Text = "Type a message…", AutoSize = true, ForeColor = Theme.Muted, BackColor = Theme.Canvas, Location = new Point(0, 2), Cursor = Cursors.IBeam };
    private readonly ChatButton send = new("", Glyph.Send, primary: true) { AccessibleName = "Send message", Size = new Size(44, 42), BackColor = Theme.Canvas };
    private readonly ChatButton stop = new("", Glyph.Stop) { AccessibleName = "Stop response", Size = new Size(44, 42), BackColor = Theme.Canvas, Surface = Theme.Tile, Visible = false };
    private readonly ToolTip tooltips = new();
    private ChatConversation current = new(ChatProvider.Ollama, ChatService.DefaultModel);
    private string lastLocalModel = ChatService.DefaultModel;
    private readonly Dictionary<ChatProvider, CloudSettings> cloudSettings = new()
    {
        [ChatProvider.OpenAi] = new CloudSettings(OpenAiService.DefaultModel),
        [ChatProvider.Anthropic] = new CloudSettings(AnthropicService.DefaultModel),
        [ChatProvider.Gemini] = new CloudSettings(GeminiService.DefaultModel)
    };
    private bool updatingModels;
    private CancellationTokenSource? pending;
    private ChatConversation? pendingConversation;
    private bool regenerating;
    private bool editingRequest;
    private MessageRow? editingRow;
    private ChatConversation? noticeConversation;
    private string? generationNotice;
    private bool online;
    private bool checking;
    private bool resizingRows;
    private bool rowLayoutPending;
    private int previousTranscriptHeight;
    private bool chatListLayoutPending;
    private bool closing;
    private bool resourcesDisposed;

    internal ChatForm(ChatService service, OpenAiService openAi, AnthropicService anthropic, GeminiService gemini, HistoryStore history, WindowPlacementStore? placement = null)
    {
        this.service = service;
        this.openAi = openAi;
        this.anthropic = anthropic;
        this.gemini = gemini;
        this.history = history;
        this.placement = placement;
        Text = "Chatbot";
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = uiFont;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        ClientSize = new Size(1170, 690);
        MinimumSize = new Size(820, 530);
        input.Font = messageFont;
        hint.Font = messageFont;
        footer.Font = smallFont;
        modelPicker.AccessibleName = "Model";
        modelPicker.DrawItem += DrawModel;
        modelPicker.SelectedIndexChanged += (_, _) =>
        {
            if (updatingModels || current.Provider != ChatProvider.Ollama || modelPicker.SelectedItem is not ModelChoice choice) return;
            current.Model = lastLocalModel = choice.Name;
            UpdateConnectionStatus();
            SaveHistory();
        };
        BuildLayout();
        input.TextChanged += (_, _) =>
        {
            current.Draft = input.Text;
            RefreshInput();
            if (historyReady && !closing)
            {
                historyTimer.Stop();
                historyTimer.Start();
            }
        };
        historyTimer.Tick += (_, _) => SaveHistory();
        streamTimer.Tick += (_, _) => RefreshStreamingPreview();
        input.GotFocus += (_, _) => RefreshInput();
        input.LostFocus += (_, _) => RefreshInput();
        input.KeyDown += InputKeyDown;
        hint.Click += (_, _) => input.Focus();
        send.Click += async (_, _) => await SendAsync();
        stop.Click += (_, _) => pending?.Cancel();
        tooltips.SetToolTip(send, "Send message (Enter)");
        tooltips.SetToolTip(stop, "Stop response");
        chatSearch.QueryChanged += (_, _) => RefreshChatList();
        chatList.ClientSizeChanged += (_, _) => ScheduleChatListLayout();
        transcript.ClientSizeChanged += (_, _) => ScheduleRowLayout();
        transcript.DpiChangedAfterParent += (_, _) => ScheduleRowLayout();
        RestoreHistory();
        historyReady = true;
        RefreshInput();
        RestoreWindowPlacement();
        Resize += (_, _) =>
        {
            if (WindowState != FormWindowState.Minimized) lastRestorableState = WindowState;
        };
        Shown += async (_, _) => await RefreshConnectionAsync();
    }

    private void BuildLayout()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Theme.Canvas };
        var sidebarColumn = new ColumnStyle(SizeType.Absolute, DefaultSidebarWidth);
        shell.ColumnStyles.Add(sidebarColumn);
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 6));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var sidebar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Theme.Sidebar, Padding = new Padding(9, 25, 9, 14), Margin = Padding.Empty };
        sidebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        var brand = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Sidebar, Margin = new Padding(8, 0, 8, 0) };
        brand.Controls.Add(new GlyphView { Glyph = Glyph.Spark, ForeColor = Theme.Accent, Surface = Theme.Sidebar, BackColor = Theme.Sidebar, Width = 39, Height = 42, IconPadding = 2, Margin = new Padding(0, 3, 6, 0) });
        brand.Controls.Add(new Label { Text = "Chatbot", Font = brandFont, AutoSize = true, ForeColor = Theme.Ink, Margin = new Padding(0, 7, 0, 0) });
        var newChat = new ChatButton("New chat", Glyph.Plus, primary: true) { Dock = DockStyle.Fill, Margin = new Padding(9, 0, 9, 24) };
        newChat.Click += (_, _) => StartConversation();
        var settings = new ChatButton("Settings", Glyph.Gear) { Dock = DockStyle.Fill, AlignLeft = true, Margin = new Padding(8, 0, 8, 0) };
        settings.Click += (_, _) => ShowConnections();
        sidebar.Controls.Add(brand, 0, 0);
        sidebar.Controls.Add(newChat, 0, 1);
        sidebar.Controls.Add(chatSearch, 0, 2);
        sidebar.Controls.Add(new ThemedScrollHost(chatList, "Scroll chat list"), 0, 3);
        sidebar.Controls.Add(settings, 0, 4);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(22, 27, 22, 14), Margin = Padding.Empty, BackColor = Theme.Canvas };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var headerRow = new RowStyle(SizeType.Absolute, 54);
        body.RowStyles.Add(headerRow);
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var composerRow = new RowStyle(SizeType.Absolute, 64);
        body.RowStyles.Add(composerRow);
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        Control header = BuildConversationHeader(headerRow);

        var composer = new RoundedSurface
        {
            Dock = DockStyle.Fill, Surface = Theme.Canvas, Outline = Theme.Accent,
            BackColor = Theme.Canvas, Padding = new Padding(12, 8, 8, 8),
            CornerRadius = 15, Margin = new Padding(0, 0, 0, 2)
        };
        var composerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1,
            Margin = Padding.Empty, BackColor = Theme.Canvas
        };
        composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
        composerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var chatGlyph = new GlyphView
        {
            Glyph = Glyph.Chat, Surface = Theme.Canvas, BackColor = Theme.Canvas, ForeColor = Theme.Muted,
            Size = new Size(28, 28), IconPadding = 3, Anchor = AnchorStyles.Top, Margin = new Padding(0, 13, 0, 0)
        };
        var editor = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Canvas, Padding = new Padding(0, 9, 4, 3),
            Margin = Padding.Empty
        };
        editor.Controls.Add(new ThemedScrollHost(input, "Scroll message draft"));
        editor.Controls.Add(hint);
        hint.BringToFront();
        hint.Location = editor.DisplayRectangle.Location;

        var actions = new Panel { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
        send.Anchor = stop.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        actions.SizeChanged += (_, _) =>
        {
            int height = LogicalToDeviceUnits(42);
            int top = Math.Max(0, actions.ClientSize.Height - height);
            if (composerRow.Height <= LogicalToDeviceUnits(64)) top /= 2;
            var bounds = new Rectangle(0, top, actions.ClientSize.Width, height);
            send.Bounds = stop.Bounds = bounds;
        };
        actions.Controls.Add(send);
        actions.Controls.Add(stop);
        composerLayout.Controls.Add(chatGlyph, 0, 0);
        composerLayout.Controls.Add(editor, 1, 0);
        composerLayout.Controls.Add(actions, 2, 0);
        composer.Controls.Add(composerLayout);
        body.Controls.Add(header, 0, 0);
        body.Controls.Add(new ThemedScrollHost(transcript, "Scroll conversation"), 0, 1);
        body.Controls.Add(composer, 0, 2);

        const int maximumLines = 6;
        bool fittingComposer = false;
        int measuredWidth = 0;
        void FitComposer()
        {
            if (fittingComposer || !input.IsHandleCreated || input.ClientSize.Width < 1) return;
            fittingComposer = true;
            try
            {
                measuredWidth = input.ClientSize.Width;
                // The native edit control counts visual lines, including wrapped text and trailing blank lines.
                int lines = input.GetLineFromCharIndex(input.TextLength) + 1;
                var scrollBars = lines > maximumLines ? ScrollBars.Vertical : ScrollBars.None;
                if (input.ScrollBars != scrollBars)
                    input.ScrollBars = scrollBars;
                int padding = composer.Padding.Vertical + editor.Padding.Vertical + composer.Margin.Vertical;
                int height = Math.Max(LogicalToDeviceUnits(64), padding + input.Font.Height * Math.Min(lines, maximumLines));
                if ((int)composerRow.Height == height) return;

                int scrollOffset = -transcript.AutoScrollPosition.Y;
                bool follow = scrollOffset >= Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height - 8);
                composerRow.Height = height;
                body.PerformLayout();
                if (follow)
                    ThemedScrollHost.ScrollTo(transcript, new Point(0, Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height)));
            }
            finally { fittingComposer = false; }
        }
        input.HandleCreated += (_, _) => FitComposer();
        input.TextChanged += (_, _) => FitComposer();
        input.FontChanged += (_, _) => FitComposer();
        input.SizeChanged += (_, _) =>
        {
            if (input.ClientSize.Width != measuredWidth) FitComposer();
        };

        var footerRow = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1, BackColor = Theme.Canvas };
        footerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 27));
        footerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerRow.Controls.Add(new GlyphView { Glyph = Glyph.Computer, ForeColor = Theme.Muted, Surface = Theme.Canvas, BackColor = Theme.Canvas, IconPadding = 3, Width = 23, Height = 23, Anchor = AnchorStyles.None, Margin = Padding.Empty }, 0, 0);
        footerRow.Controls.Add(footer, 1, 0);
        body.Controls.Add(footerRow, 0, 3);
        shell.Controls.Add(sidebar, 0, 0);
        conversationView = body;
        workspace.Controls.Add(body);
        shell.Controls.Add(workspace, 2, 0);
        Controls.Add(shell);
        ConfigureSidebarResize(shell, sidebarColumn);
    }

    private Control BuildConversationHeader(RowStyle row)
    {
        var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Canvas };
        var badge = new RoundedSurface
        {
            Surface = ProviderSurface, BackColor = Theme.Canvas, CornerRadius = 14
        };
        badge.Controls.Add(providerIcon);
        badge.Controls.Add(providerLabel);

        var modelSurface = new RoundedSurface
        {
            Surface = Color.White, Outline = Theme.Border, BackColor = Theme.Canvas, CornerRadius = 10
        };
        var arrow = new GlyphView
        {
            Glyph = Glyph.Chevron, Surface = Color.White, BackColor = Color.White,
            ForeColor = Theme.Muted, IconPadding = 3, CornerRadius = 0, Cursor = Cursors.Hand
        };
        modelSurface.Controls.Add(modelPicker);
        modelSurface.Controls.Add(cloudModelDisplay);
        modelSurface.Controls.Add(arrow);
        arrow.BringToFront();

        modelPicker.VisibleChanged += (_, _) => arrow.Visible = modelPicker.Visible;
        modelPicker.EnabledChanged += (_, _) => arrow.Cursor = modelPicker.Enabled ? Cursors.Hand : Cursors.Default;
        arrow.Click += (_, _) =>
        {
            if (!modelPicker.Enabled) return;
            modelPicker.Focus();
            modelPicker.DroppedDown = !modelPicker.DroppedDown;
        };

        providerLabel.Font = uiFont;
        modelPicker.Font = uiFont;
        cloudModelDisplay.Font = uiFont;
        connection.Font = smallFont;
        header.Controls.Add(badge);
        header.Controls.Add(modelSurface);
        header.Controls.Add(connection);

        void FitHeader()
        {
            int width = header.ClientSize.Width;
            if (width <= 0) return;

            int height = LogicalToDeviceUnits(42);
            int gap = LogicalToDeviceUnits(12);
            int statusWidth = connection.GetPreferredSize(Size.Empty).Width + LogicalToDeviceUnits(4);
            int iconSize = LogicalToDeviceUnits(24);
            int inset = LogicalToDeviceUnits(10);
            int textLeft = inset + iconSize + LogicalToDeviceUnits(6);
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            Size providerText = TextRenderer.MeasureText(providerLabel.Text, providerLabel.Font, Size.Empty, flags);
            int badgeWidth = Math.Min(width / 2, textLeft + providerText.Width + inset);
            int remaining = width - badgeWidth - gap;
            bool compact = remaining - gap - statusWidth < LogicalToDeviceUnits(210);
            int availableForModel = compact ? remaining : remaining - gap - statusWidth;
            int modelWidth = Math.Max(1, Math.Min(availableForModel, LogicalToDeviceUnits(332)));

            header.SuspendLayout();
            try
            {
                badge.Bounds = new Rectangle(0, 0, badgeWidth, height);
                providerIcon.Bounds = new Rectangle(inset, (height - iconSize) / 2, iconSize, iconSize);
                int providerTextHeight = Math.Min(height, providerText.Height);
                providerLabel.Bounds = new Rectangle(textLeft, (height - providerTextHeight) / 2,
                    Math.Max(1, badgeWidth - textLeft - inset), providerTextHeight);

                modelSurface.Bounds = new Rectangle(badge.Right + gap, 0, modelWidth, height);
                int modelInset = LogicalToDeviceUnits(5);
                int pickerWidth = Math.Max(1, modelWidth - modelInset * 2);
                modelPicker.SetBounds(modelInset, (height - modelPicker.PreferredHeight) / 2, pickerWidth, modelPicker.PreferredHeight);
                int cloudTextHeight = Math.Min(height, cloudModelDisplay.Font.Height + LogicalToDeviceUnits(4));
                cloudModelDisplay.Bounds = new Rectangle(modelInset, (height - cloudTextHeight) / 2, pickerWidth, cloudTextHeight);
                int arrowWidth = Math.Min(pickerWidth, LogicalToDeviceUnits(22));
                arrow.Bounds = new Rectangle(modelPicker.Right - arrowWidth, modelPicker.Top, arrowWidth, modelPicker.Height);

                int statusHeight = LogicalToDeviceUnits(24);
                connection.Bounds = compact
                    ? new Rectangle(0, height + LogicalToDeviceUnits(4), width, statusHeight)
                    : new Rectangle(modelSurface.Right + gap, 0, statusWidth, height);
            }
            finally { header.ResumeLayout(false); }

            int rowHeight = LogicalToDeviceUnits(compact ? 76 : 54);
            if (row.Height != rowHeight) row.Height = rowHeight;
        }

        header.ClientSizeChanged += (_, _) => FitHeader();
        Load += (_, _) => FitHeader();
        connection.TextChanged += (_, _) => FitHeader();
        providerLabel.TextChanged += (_, _) => FitHeader();
        return header;
    }

    private void ConfigureSidebarResize(TableLayoutPanel shell, ColumnStyle sidebarColumn)
    {
        var divider = new Panel
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Canvas,
            Cursor = Cursors.VSplit, AccessibleRole = AccessibleRole.Grip,
            AccessibleName = "Resize chat sidebar"
        };
        var guide = new Panel { BackColor = Theme.Muted, Visible = false, Enabled = false, TabStop = false };
        shell.Controls.Add(divider, 1, 0);
        Controls.Add(guide);

        bool dragging = false;
        int startX = 0;
        int startWidth = 0;

        int ClampWidth(int desired)
        {
            int maximum = shell.ClientSize.Width / 3;
            int minimum = Math.Min(LogicalToDeviceUnits(MinimumSidebarWidth), maximum);
            return Math.Clamp(desired, minimum, maximum);
        }

        void FitSidebar()
        {
            if (shell.ClientSize.Width < 1) return;
            int width = ClampWidth(LogicalToDeviceUnits(preferredSidebarWidth));
            if (sidebarColumn.Width != width) sidebarColumn.Width = width;
        }

        int DragWidth(MouseEventArgs e) => ClampWidth(startWidth + divider.PointToScreen(e.Location).X - startX);

        void ShowGuide(int width)
        {
            guide.Bounds = new Rectangle(shell.Left + width, shell.Top, LogicalToDeviceUnits(2), shell.Height);
            guide.BringToFront();
            guide.Visible = true;
        }

        void EndDrag()
        {
            dragging = false;
            guide.Hide();
            divider.Capture = false;
            divider.Invalidate();
        }

        divider.Paint += (_, e) =>
        {
            using var border = new Pen(dragging || divider.ClientRectangle.Contains(divider.PointToClient(Cursor.Position))
                ? Theme.Accent : Theme.Border);
            int x = divider.ClientSize.Width / 2;
            e.Graphics.DrawLine(border, x, 0, x, divider.ClientSize.Height);
        };
        divider.MouseEnter += (_, _) => divider.Invalidate();
        divider.MouseLeave += (_, _) => divider.Invalidate();
        divider.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            startX = divider.PointToScreen(e.Location).X;
            startWidth = (int)sidebarColumn.Width;
            dragging = true;
            divider.Capture = true;
            ShowGuide(startWidth);
            divider.Invalidate();
        };
        divider.MouseMove += (_, e) =>
        {
            if (dragging) ShowGuide(DragWidth(e));
        };
        divider.MouseUp += (_, e) =>
        {
            if (!dragging || e.Button != MouseButtons.Left) return;
            int width = DragWidth(e);
            EndDrag();
            if (width == startWidth) return;

            preferredSidebarWidth = Math.Max(MinimumSidebarWidth, (int)Math.Round(width * 96.0 / DeviceDpi));
            FitSidebar();
        };
        divider.MouseCaptureChanged += (_, _) =>
        {
            if (dragging && !divider.Capture) EndDrag();
        };
        shell.ClientSizeChanged += (_, _) =>
        {
            if (dragging) EndDrag();
            FitSidebar();
        };
        Load += (_, _) => FitSidebar();
    }

    private void RestoreHistory()
    {
        var restored = history.Load();
        conversations.AddRange(restored.Conversations);
        if (conversations.Count == 0)
        {
            StartConversation();
            return;
        }

        lastLocalModel = conversations.FirstOrDefault(chat => chat.Provider == ChatProvider.Ollama)?.Model ?? ChatService.DefaultModel;
        foreach (var provider in cloudSettings.Keys.ToArray())
        {
            if (conversations.FirstOrDefault(chat => chat.Provider == provider) is { } chat)
                cloudSettings[provider] = new CloudSettings(chat.Model);
        }
        SelectConversation(conversations[restored.SelectedIndex]);
    }

    private bool SaveHistory()
    {
        historyTimer.Stop();
        if (!historyReady || closing) return false;
        bool saved = history.Save(conversations, conversations.IndexOf(current));
        RefreshFooter();
        return saved;
    }

    private bool IsEmptyChat => current.Turns.Count == 0 && current.Draft.Length == 0 && current.CustomTitle is null && current.SystemInstruction.Length == 0;

    private void StartConversation()
    {
        CloseSettings();
        chatSearch.Clear();
        if (conversations.Count > 0 && IsEmptyChat) { input.Focus(); return; }
        StartConversation(current.Provider, current.Model);
    }

    private void StartConversation(ChatProvider provider, string model, OllamaOptions? localOptions = null, CloudGenerationOptions? cloudOptions = null)
    {
        chatSearch.Clear();
        if (conversations.Count > 0 && current.Provider == provider && IsEmptyChat)
            conversations.Remove(current);
        var conversation = new ChatConversation(provider, model);
        if (provider == ChatProvider.Ollama)
            conversation.LocalOptions = localOptions ?? (current.Provider == ChatProvider.Ollama ? current.LocalOptions : OllamaOptions.Default);
        else
            conversation.CloudOptions = (cloudOptions ?? (current.Provider == provider ? current.CloudOptions : CloudGenerationOptions.Default)).For(provider, model);
        conversations.Insert(0, conversation);
        SelectConversation(conversation);
        input.Focus();
    }

    private void SelectConversation(ChatConversation conversation, bool save = true)
    {
        bool wasInSettings = settingsPage is not null;
        CloseSettings();
        if (wasInSettings && ReferenceEquals(conversation, current)) return;
        if (ReferenceEquals(current, conversation)) return;
        current = conversation;
        input.Text = conversation.Draft;
        RefreshModelPicker();
        UpdateConnectionStatus();
        RefreshChatList();
        RenderConversation();
        RefreshInput();
        if (save) SaveHistory();
    }

    private void RefreshChatList()
    {
        chatList.SuspendLayout();
        DisposeChildren(chatList);
        string query = chatSearch.Query;
        foreach (var chat in conversations.Where(chat => chat.Matches(query)))
        {
            var card = new ConversationCard(chat.Title, ReferenceEquals(chat, current), chat.SystemInstruction.Length > 0,
                () => SelectConversation(chat), CreateConversationMenu(chat));
            chatList.Controls.Add(card);
        }
        if (chatList.Controls.Count == 0 && query.Length > 0)
        {
            chatList.Controls.Add(new Label
            {
                Text = "No matching chats",
                Height = 60,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Muted,
                Font = smallFont,
                Margin = Padding.Empty
            });
        }
        ResizeChatList();
        chatList.ResumeLayout();
    }

    private ContextMenuStrip CreateConversationMenu(ChatConversation conversation)
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new ConversationMenuRenderer(),
            ShowImageMargin = false,
            Font = uiFont,
            BackColor = Theme.Canvas,
            ForeColor = Theme.Ink
        };
        var rename = new ToolStripMenuItem("Rename");
        var system = new ToolStripMenuItem("System instruction…") { Enabled = CanEditSystemInstruction(conversation) };
        var export = new ToolStripMenuItem("Export…") { Enabled = CanExport(conversation) };
        var delete = new ToolStripMenuItem("Delete")
        {
            ForeColor = Theme.Error,
            Enabled = !ReferenceEquals(conversation, pendingConversation)
        };
        rename.Click += (_, _) => BeginInvoke(() => RenameConversation(conversation));
        system.Click += (_, _) => BeginInvoke(() => EditSystemInstruction(conversation));
        export.Click += (_, _) => BeginInvoke(() => ExportConversation(conversation));
        delete.Click += (_, _) => BeginInvoke(() => DeleteConversation(conversation));
        menu.Items.AddRange([rename, system, export, delete]);
        menu.Opening += (_, _) =>
        {
            delete.Enabled = !ReferenceEquals(conversation, pendingConversation);
            system.Enabled = CanEditSystemInstruction(conversation);
            export.Enabled = CanExport(conversation);
        };
        return menu;
    }

    private bool CanExport(ChatConversation conversation) =>
        conversations.Contains(conversation) && conversation.Turns.Count > 0 && !ReferenceEquals(conversation, pendingConversation);

    private void ExportConversation(ChatConversation conversation)
    {
        if (!CanExport(conversation)) return;
        using var dialog = new SaveFileDialog
        {
            Title = "Export conversation",
            Filter = "Markdown (*.md)|*.md|Text (*.txt)|*.txt",
            FileName = ConversationExporter.SuggestedFileName(conversation.Title),
            DefaultExt = "md", AddExtension = true, OverwritePrompt = true,
            CheckPathExists = true, RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK || !CanExport(conversation)) return;

        string extension = Path.GetExtension(dialog.FileName);
        var format = extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) ||
            (!extension.Equals(".md", StringComparison.OrdinalIgnoreCase) && dialog.FilterIndex == 2)
            ? ConversationExportFormat.Text : ConversationExportFormat.Markdown;
        if (!ConversationExporter.Save(dialog.FileName, conversation, format))
            MessageBox.Show(this, "The conversation could not be exported. Choose a writable location and try again.",
                "Export conversation", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private bool CanEditSystemInstruction(ChatConversation conversation) =>
        conversations.Contains(conversation) && !ReferenceEquals(conversation, pendingConversation);

    private void EditSystemInstruction(ChatConversation conversation)
    {
        if (!CanEditSystemInstruction(conversation)) return;
        using var dialog = new SystemInstructionDialog(conversation.SystemInstruction) { Font = uiFont };
        if (dialog.ShowDialog(this) != DialogResult.OK || !CanEditSystemInstruction(conversation)) return;

        string previous = conversation.SystemInstruction;
        if (previous == dialog.Instruction) return;

        conversation.SystemInstruction = dialog.Instruction;
        if (!SaveHistory())
        {
            conversation.SystemInstruction = previous;
            return;
        }

        Point scroll = chatList.AutoScrollPosition;
        RefreshChatList();
        ThemedScrollHost.ScrollTo(chatList, new Point(0, -scroll.Y));
    }

    private void RenameConversation(ChatConversation conversation)
    {
        if (!conversations.Contains(conversation)) return;
        using var dialog = new ConversationDialog(conversation.Title, rename: true) { Font = uiFont };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        string? previous = conversation.CustomTitle;
        conversation.CustomTitle = dialog.NewTitle;
        if (!SaveHistory()) conversation.CustomTitle = previous;
        RefreshChatList();
    }

    private void DeleteConversation(ChatConversation conversation)
    {
        int index = conversations.IndexOf(conversation);
        if (index < 0 || ReferenceEquals(conversation, pendingConversation)) return;
        using var dialog = new ConversationDialog(conversation.Title, rename: false) { Font = uiFont };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        // Commit the proposed list before changing the visible history.
        var next = conversations.Where(chat => !ReferenceEquals(chat, conversation)).ToList();
        if (next.Count == 0) next.Add(new ChatConversation(conversation.Provider, conversation.Model));
        ChatConversation selected = ReferenceEquals(conversation, current) ? next[Math.Min(index, next.Count - 1)] : current;
        historyTimer.Stop();
        if (!history.Save(next, next.IndexOf(selected)))
        {
            RefreshFooter();
            return;
        }

        conversations.Clear();
        conversations.AddRange(next);
        if (!ReferenceEquals(selected, current))
            SelectConversation(selected, save: false);
        else
            RefreshChatList();
        RefreshFooter();
        historyTimer.Stop();
    }

    private void ScheduleChatListLayout()
    {
        if (closing || chatListLayoutPending) return;
        if (!IsHandleCreated) { ResizeChatList(); return; }

        // WinForms may still be calculating scrollbar visibility during ClientSizeChanged.
        chatListLayoutPending = true;
        BeginInvoke(() =>
        {
            chatListLayoutPending = false;
            if (closing) return;
            ResizeChatList();
            chatList.PerformLayout();
        });
    }

    private void ResizeChatList()
    {
        // The client area already excludes the vertical scrollbar. Leave a pixel for WinForms' scroll extent.
        foreach (Control control in chatList.Controls)
            control.Width = Math.Max(1, chatList.ClientSize.Width - control.Margin.Horizontal - 1);
    }

    private void RenderConversation(bool follow = true)
    {
        int previous = -transcript.AutoScrollPosition.Y;
        ThemedScrollHost.ScrollTo(transcript, Point.Empty);
        transcript.SuspendLayout();
        editingRow = null;
        assistantRows.Clear();
        DisposeChildren(transcript);
        if (current.Turns.Count == 0)
        {
            var empty = new Label { Text = "Start a conversation", ForeColor = Theme.Muted, Font = messageFont, AutoSize = true, Location = new Point(15, 24), Margin = new Padding(15, 24, 0, 0) };
            transcript.Controls.Add(empty);
        }
        foreach (var turn in current.Turns)
        {
            var owner = current;
            var userRow = new MessageRow(turn.Prompt, fromUser: true, copyText: turn.Prompt,
                editAction: row => BeginEditing(owner, turn, row)) { Font = messageFont };
            userRow.SetEditingEnabled(CanGenerate, CanGenerate);
            transcript.Controls.Add(userRow);
            string reply = turn.Reply ?? turn.Error ?? "Thinking…";
            // Status annotations belong to the UI, not the model's Markdown or copied code.
            var statuses = new List<string>();
            if (turn.ReplyTruncated) statuses.Add("Response reached the output limit.");
            if (turn.ReplyInterrupted) statuses.Add("Response stopped.");
            // Only the latest completed or failed turn can be regenerated without discarding later messages.
            bool canRetry = ReferenceEquals(turn, current.Turns[^1]) && (turn.Reply is not null || turn.Error is not null);
            var row = new MessageRow(reply, fromUser: false, error: turn.Error is not null,
                formatted: turn.Reply is not null, copyText: turn.Reply,
                regenerateAction: canRetry ? () => RegenerateAsync(owner, turn) : null,
                statusText: string.Join("\n", statuses), statusFont: smallFont) { Font = messageFont };
            row.SetRegenerationEnabled(CanGenerate);
            transcript.Controls.Add(row);
            assistantRows[turn] = row;
            if (ReferenceEquals(current, pendingConversation) && ReferenceEquals(streamingTurn, turn))
                row.ShowStreamingText(liveText.Length == 0 ? "Thinking…" : liveText.ToString());
        }
        ResizeRows();
        transcript.ResumeLayout(true);
        ThemedScrollHost.ScrollTo(transcript, new Point(0, follow ? Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height) : previous));
    }

    private void RefreshStreamingPreview(bool force = false)
    {
        if (closing || streamingTurn is null || !ReferenceEquals(current, pendingConversation) ||
            !assistantRows.TryGetValue(streamingTurn, out var row) || (!force && displayedLength == liveText.Length)) return;
        bool follow = -transcript.AutoScrollPosition.Y >=
            Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height - 8);
        displayedLength = liveText.Length;
        transcript.SuspendLayout();
        try
        {
            int previousHeight = row.Height;
            row.ShowStreamingText(liveText.Length == 0 ? "Thinking…" : liveText.ToString());
            row.ResizeRow(row.Width);
            int difference = row.Height - previousHeight;
            if (difference != 0)
            {
                // Only the growing row needs measuring; move the rows below it without re-rendering their Markdown.
                int index = transcript.Controls.IndexOf(row);
                for (int i = index + 1; i < transcript.Controls.Count; i++)
                    transcript.Controls[i].Top += difference;
                transcript.AutoScrollMinSize = new Size(0, Math.Max(0, transcript.AutoScrollMinSize.Height + difference));
            }
        }
        finally { transcript.ResumeLayout(true); }
        if (follow) ThemedScrollHost.ScrollTo(transcript, new Point(0, Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height)));
    }

    private void BeginStreaming(ChatTurn turn)
    {
        streamingTurn = turn;
        liveText.Clear();
        displayedLength = -1;
        RefreshStreamingPreview(force: true);
        streamTimer.Start();
    }

    private void EndStreaming()
    {
        if (!closing) streamTimer.Stop();
        if (!closing && streamingTurn is not null && assistantRows.TryGetValue(streamingTurn, out var row))
            row.HideStreamingText();
        streamingTurn = null;
        liveText.Clear();
        displayedLength = -1;
    }

    private void ScheduleRowLayout()
    {
        int oldHeight = previousTranscriptHeight;
        previousTranscriptHeight = transcript.ClientSize.Height;
        if (closing || rowLayoutPending) return;
        if (!IsHandleCreated) { ResizeRows(); return; }

        // The native scroll range settles after the parent has finished laying out its children.
        rowLayoutPending = true;
        BeginInvoke(() =>
        {
            rowLayoutPending = false;
            if (closing) return;

            int offset = -transcript.AutoScrollPosition.Y;
            int previousEnd = Math.Max(0, transcript.AutoScrollMinSize.Height - Math.Max(oldHeight, transcript.ClientSize.Height));
            bool follow = offset >= previousEnd - LogicalToDeviceUnits(8);
            var anchor = follow ? null : transcript.Controls.OfType<MessageRow>().FirstOrDefault(row => row.Bottom > 0);
            int anchorTop = anchor?.Top ?? 0;

            ResizeRows();
            if (follow)
                ThemedScrollHost.ScrollTo(transcript, new Point(0, Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height)));
            else if (anchor is not null)
            {
                int minimumVisible = Math.Min(anchor.Height, LogicalToDeviceUnits(20));
                int targetTop = Math.Max(anchorTop, minimumVisible - anchor.Height);
                int newOffset = anchor.Top - targetTop - transcript.AutoScrollPosition.Y;
                ThemedScrollHost.ScrollTo(transcript, new Point(0, Math.Max(0, newOffset)));
            }
        });
    }

    private void ResizeRows()
    {
        if (resizingRows) return;
        resizingRows = true;
        transcript.SuspendLayout();
        try
        {
            int availableWidth = Math.Max(0, transcript.ClientSize.Width - transcript.Padding.Horizontal);
            int width = Math.Max(LogicalToDeviceUnits(80), Math.Min(availableWidth, LogicalToDeviceUnits(920)));
            int left = transcript.Padding.Left + Math.Max(0, (availableWidth - width) / 2);
            int offset = transcript.AutoScrollPosition.Y;
            int y = transcript.Padding.Top;
            foreach (var row in transcript.Controls.OfType<MessageRow>())
            {
                row.ResizeRow(width);
                row.Location = new Point(left, y + offset);
                y += row.Height + row.Margin.Bottom;
            }
            transcript.AutoScrollMinSize = new Size(0, y + transcript.Padding.Bottom);
        }
        finally
        {
            transcript.ResumeLayout(true);
            resizingRows = false;
        }
    }

    private static void DisposeChildren(Control parent)
    {
        for (int i = parent.Controls.Count - 1; i >= 0; i--) parent.Controls[i].Dispose();
    }

    private bool UsesCloud => current.Provider != ChatProvider.Ollama;

    private string? CloudKey(ChatProvider provider) => cloudSettings.GetValueOrDefault(provider)?.ApiKey;

    private void RefreshModelPicker()
    {
        updatingModels = true;
        modelPicker.BeginUpdate();
        try
        {
            var models = UsesCloud
                ? new[] { current.Model }
                : new[] { ChatService.DefaultModel }.Concat(installedModels).Append(current.Model).Distinct(StringComparer.OrdinalIgnoreCase);
            modelPicker.Items.Clear();
            foreach (string name in models) modelPicker.Items.Add(new ModelChoice(name));
            modelPicker.SelectedItem = modelPicker.Items.Cast<ModelChoice>()
                .First(item => item.Name.Equals(current.Model, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            modelPicker.EndUpdate();
            updatingModels = false;
        }
    }

    private async Task RefreshConnectionAsync()
    {
        if (checking || closing) return;
        checking = true;
        UpdateConnectionStatus();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            var models = await service.GetModelsAsync(timeout.Token);
            if (closing) return;
            online = true;
            installedModels.Clear();
            foreach (string model in models) installedModels.Add(model);
            if (!UsesCloud) RefreshModelPicker();
        }
        catch (Exception error) when (error is HttpRequestException or ChatServiceException or OperationCanceledException)
        {
            online = false;
            installedModels.Clear();
        }
        finally
        {
            checking = false;
            if (!closing) UpdateConnectionStatus();
        }
    }

    private string LocalStatus(string model) =>
        checking ? "● Checking…" : !online ? "● Ollama offline" : installedModels.Contains(model) ? "● Connected" : "● Model missing";

    private void UpdateConnectionStatus()
    {
        string providerName = current.Provider.DisplayName();
        providerLabel.Text = $"{providerName} • {(UsesCloud ? "Cloud" : "Local")}";
        providerIcon.Glyph = UsesCloud ? Glyph.Spark : Glyph.Llama;
        providerIcon.Invalidate();
        cloudModelDisplay.Text = UsesCloud ? current.Model : "";
        tooltips.SetToolTip(cloudModelDisplay, UsesCloud ? current.Model : null);
        tooltips.SetToolTip(modelPicker, !UsesCloud ? current.Model : null);
        cloudModelDisplay.Visible = UsesCloud;
        modelPicker.Visible = !UsesCloud;
        modelPicker.Enabled = !UsesCloud && pending is null && !checking;
        if (UsesCloud)
        {
            bool hasKey = CloudKey(current.Provider) is not null;
            connection.Text = hasKey ? "● Key set" : "● Key missing";
            connection.ForeColor = hasKey ? Theme.Muted : Theme.Error;
            tooltips.SetToolTip(connection, $"Manage the {providerName} key and model in Settings.");
            return;
        }

        bool ready = online && installedModels.Contains(current.Model);
        connection.Text = LocalStatus(current.Model);
        connection.ForeColor = ready ? Theme.Green : checking ? Theme.Muted : Theme.Error;
        tooltips.SetToolTip(connection, ready ? "Local model is ready." : online ? $"Install {current.Model} using Ollama." : "Start Ollama and refresh the connection in Settings.");
    }

    private bool CanGenerate => !closing && pending is null && (!UsesCloud || CloudKey(current.Provider) is not null);

    private async Task SendAsync()
    {
        string prompt = input.Text.Trim();
        if (!CanGenerate || editingRow is not null || string.IsNullOrWhiteSpace(prompt)) return;
        var owner = current;
        var turn = new ChatTurn(prompt);
        owner.Turns.Add(turn);
        await GenerateAsync(owner, turn, regenerate: false);
    }

    private async Task RegenerateAsync(ChatConversation owner, ChatTurn turn)
    {
        if (!CanGenerate || editingRow is not null || !ReferenceEquals(owner, current) || owner.Turns.Count == 0 ||
            !ReferenceEquals(owner.Turns[^1], turn) || (turn.Reply is null && turn.Error is null)) return;
        await GenerateAsync(owner, turn, regenerate: true);
    }

    private void BeginEditing(ChatConversation owner, ChatTurn turn, MessageRow row)
    {
        if (!CanGenerate || editingRow is not null || !ReferenceEquals(current, owner) || !owner.Turns.Contains(turn)) return;
        editingRow = row;
        row.BeginEdit(turn.Prompt, !ReferenceEquals(turn, owner.Turns[^1]), smallFont,
            prompt => EditMessageAsync(owner, turn, prompt), () => CancelEditing(row));
        ResizeRows();
        transcript.PerformLayout();
        RefreshInput();
        row.FocusEditor();
    }

    private void CancelEditing(MessageRow row)
    {
        if (pending is not null || !ReferenceEquals(editingRow, row)) return;
        row.EndEdit();
        editingRow = null;
        ResizeRows();
        transcript.PerformLayout();
        RefreshInput();
    }

    private async Task EditMessageAsync(ChatConversation owner, ChatTurn turn, string prompt)
    {
        prompt = prompt.Trim();
        if (!CanGenerate || editingRow is null || !ReferenceEquals(current, owner) || !owner.Turns.Contains(turn) ||
            string.IsNullOrWhiteSpace(prompt) || prompt == turn.Prompt.Trim()) return;
        await GenerateAsync(owner, turn, regenerate: false, editedPrompt: prompt);
    }

    private async Task GenerateAsync(ChatConversation owner, ChatTurn turn, bool regenerate, string? editedPrompt = null)
    {
        bool cloud = owner.Provider != ChatProvider.Ollama;
        string? apiKey = CloudKey(owner.Provider);
        string model = owner.Model;
        string instruction = owner.SystemInstruction;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        pending = request;
        pendingConversation = owner;
        regenerating = regenerate;
        editingRequest = editedPrompt is not null;
        bool replacesExisting = regenerate || editingRequest;
        noticeConversation = null;
        generationNotice = null;
        if (!replacesExisting)
        {
            input.Clear();
            RefreshChatList();
            RenderConversation();
            SaveHistory();
        }
        RefreshInput();
        string? failure = null;
        try
        {
            string reply;
            bool truncated = false;
            List<System.Text.Json.JsonElement>? geminiHistory = null;
            switch (owner.Provider)
            {
                case ChatProvider.OpenAi:
                    BeginStreaming(turn);
                    (reply, truncated) = await openAi.SendAsync(apiKey!, model, owner.ContextFor(turn, editedPrompt), request.Token,
                        fragment => liveText.Append(fragment), owner.CloudOptions, instruction);
                    break;
                case ChatProvider.Anthropic:
                    BeginStreaming(turn);
                    (reply, truncated) = await anthropic.SendAsync(apiKey!, model, owner.ContextFor(turn, editedPrompt), request.Token,
                        fragment => liveText.Append(fragment), owner.CloudOptions, instruction);
                    break;
                case ChatProvider.Gemini:
                    try { geminiHistory = owner.GeminiContextBefore(turn); }
                    catch (InvalidOperationException) { throw new ChatServiceException("Gemini conversation history is incomplete. Start a new chat."); }
                    BeginStreaming(turn);
                    var response = await gemini.SendAsync(apiKey!, model, geminiHistory, editedPrompt ?? turn.Prompt, request.Token,
                        fragment => liveText.Append(fragment), owner.CloudOptions, instruction);
                    geminiHistory.AddRange(response.Steps);
                    reply = response.Text;
                    truncated = response.Truncated;
                    break;
                default:
                    BeginStreaming(turn);
                    (reply, truncated) = await service.SendAsync(model, owner.ContextFor(turn, editedPrompt), request.Token,
                        fragment => liveText.Append(fragment), owner.LocalOptions, instruction);
                    online = true;
                    installedModels.Add(model);
                    break;
            }

            // Replacement requests must not modify the old conversation until generation succeeds.
            request.Token.ThrowIfCancellationRequested();
            if (editedPrompt is not null)
            {
                var replacement = new ChatTurn(editedPrompt) { Reply = reply, ReplyTruncated = truncated };
                if (!CommitRewind(owner, turn, replacement, geminiHistory))
                    throw new ChatServiceException("The edited conversation could not be saved.");
            }
            else
            {
                turn.Reply = reply;
                turn.Error = null;
                turn.ReplyTruncated = truncated;
                turn.ReplyInterrupted = false;
                if (geminiHistory is not null)
                {
                    owner.GeminiHistory.Clear();
                    owner.GeminiHistory.AddRange(geminiHistory);
                }
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            if (!closing && !replacesExisting && ReferenceEquals(streamingTurn, turn) && !string.IsNullOrWhiteSpace(liveText.ToString()))
            {
                // The user explicitly stopped a new response. Keep the partial text, but exclude it from future context.
                turn.Reply = liveText.ToString();
                turn.ReplyInterrupted = true;
                turn.Error = null;
            }
            else failure = "Response stopped.";
        }
        catch (OperationCanceledException) { failure = "The model timed out. Try a shorter message."; }
        catch (HttpRequestException)
        {
            if (!cloud) online = false;
            failure = cloud ? $"Couldn't connect to {owner.Provider.DisplayName()}. Check your internet connection and try again."
                : "Couldn't connect to Ollama. Make sure it is running and try again.";
        }
        catch (ChatServiceException error) { failure = error.Message; }
        finally
        {
            if (failure is not null)
            {
                if (replacesExisting)
                {
                    noticeConversation = owner;
                    generationNotice = editedPrompt is not null ? $"Original conversation kept. {failure}" : turn.Reply is not null ? $"Previous response kept. {failure}" : failure;
                }
                else turn.Error = failure;
            }
            EndStreaming();
            pending = null;
            pendingConversation = null;
            regenerating = false;
            editingRequest = false;
            if (!closing)
            {
                if (ReferenceEquals(owner, current) && !(editedPrompt is not null && failure is not null && editingRow is not null))
                    RenderConversation(editedPrompt is not null && failure is null ||
                        -transcript.AutoScrollPosition.Y >= Math.Max(0, transcript.AutoScrollMinSize.Height - transcript.ClientSize.Height - 8));
                ResizeRows();
                RefreshInput();
                UpdateConnectionStatus();
                if (editedPrompt is not null || chatSearch.Query.Length > 0) RefreshChatList();
                SaveHistory();
            }
        }
    }

    private bool CommitRewind(ChatConversation owner, ChatTurn original, ChatTurn replacement,
        List<System.Text.Json.JsonElement>? geminiHistory)
    {
        int index = owner.Turns.IndexOf(original);
        if (index < 0) return false;
        var removedTurns = owner.Turns.Skip(index).ToArray();
        var previousSteps = owner.GeminiHistory.ToArray();
        owner.Turns.RemoveRange(index, removedTurns.Length);
        owner.Turns.Add(replacement);
        if (geminiHistory is not null)
        {
            owner.GeminiHistory.Clear();
            owner.GeminiHistory.AddRange(geminiHistory);
        }
        // If persistence fails, restore the original suffix and provider history.
        if (SaveHistory()) return true;
        owner.Turns.RemoveAt(index);
        owner.Turns.AddRange(removedTurns);
        owner.GeminiHistory.Clear();
        owner.GeminiHistory.AddRange(previousSteps);
        return false;
    }

    private void RefreshInput()
    {
        hint.Visible = input.TextLength == 0 && !input.Focused;
        bool canStart = CanGenerate && editingRow is null;
        send.Enabled = canStart && !string.IsNullOrWhiteSpace(input.Text);
        foreach (var row in transcript.Controls.OfType<MessageRow>())
        {
            row.SetRegenerationEnabled(canStart);
            row.SetEditingEnabled(canStart, CanGenerate);
        }
        bool generating = pending is not null;
        stop.Enabled = generating;
        stop.Visible = generating;
        send.Visible = !generating;
        modelPicker.Enabled = !UsesCloud && pending is null && !checking;
        RefreshFooter();
    }

    private void RefreshFooter()
    {
        bool hasNotice = ReferenceEquals(noticeConversation, current) && generationNotice is not null;
        string description = editingRequest && ReferenceEquals(pendingConversation, current) ? "Updating message and regenerating…"
            : regenerating && ReferenceEquals(pendingConversation, current) ? "Regenerating a response…"
            : hasNotice ? generationNotice!
            : UsesCloud ? $"Cloud model • Messages are sent to {current.Provider.DisplayName()}"
            : pending is null ? "Local model • Messages stay on this device" : "Generating a response…";
        footer.Text = history.Warning is null ? description : $"History unavailable • {description}";
        footer.ForeColor = history.Warning is null && !hasNotice ? Theme.Muted : Theme.Error;
        tooltips.SetToolTip(footer, history.Warning ?? description);
    }

    private async void InputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || e.Shift) return;
        e.SuppressKeyPress = true;
        await SendAsync();
    }

    private void ShowConnections()
    {
        if (settingsPage is not null) return;
        string localModel = UsesCloud ? lastLocalModel : current.Model;
        CloudSettings GetCloudSettings(ChatProvider provider)
        {
            var saved = cloudSettings[provider];
            return provider == current.Provider ? new CloudSettings(current.Model, saved.ApiKey) : saved;
        }

        OllamaOptions localOptions = UsesCloud
            ? conversations.FirstOrDefault(chat => chat.Provider == ChatProvider.Ollama)?.LocalOptions ?? OllamaOptions.Default
            : current.LocalOptions;
        CloudGenerationOptions GetCloudOptions(ChatProvider provider) => provider == current.Provider
            ? current.CloudOptions : conversations.FirstOrDefault(chat => chat.Provider == provider && chat.Model == GetCloudSettings(provider).Model)?.CloudOptions
                ?? CloudGenerationOptions.Default;
        var page = new SettingsPage(current.Provider, localModel, GetCloudSettings, RefreshConnectionAsync,
            () => LocalStatus(localModel), localOptions, GetCloudOptions, uiFont, smallFont);
        settingsPage = page;
        page.CloseRequested += (_, _) => CloseSettings();
        page.ApplyRequested += (_, _) => ApplyConnectionSettings(page);
        workspace.Controls.Add(page);
        page.BringToFront();
        conversationView?.Hide();
        page.SelectNextControl(null, true, true, true, false);
    }

    private void CloseSettings()
    {
        if (settingsPage is not { } page) return;
        settingsPage = null;
        page.Dispose();
        conversationView?.Show();
        if (editingRow is { } row) row.FocusEditor();
        else input.Focus();
    }

    private void ApplyConnectionSettings(SettingsPage page)
    {
        var provider = page.Provider;
        string model = page.CloudModel;
        string key = page.ApiKey;
        OllamaOptions local = page.LocalOptions;
        CloudGenerationOptions cloud = page.CloudOptions;
        CloseSettings();

        if (provider != ChatProvider.Ollama)
        {
            string? previousKey = CloudKey(provider);
            bool keyReplaced = previousKey is not null && !string.Equals(previousKey, key, StringComparison.Ordinal);
            cloudSettings[provider] = new CloudSettings(model, key);
            // Entering the first key after a restart unlocks the restored conversation.
            if (provider != current.Provider || keyReplaced || current.Model != model)
                StartConversation(provider, model, cloudOptions: cloud);
            else
            {
                current.CloudOptions = cloud;
                SaveHistory();
                UpdateConnectionStatus();
                RefreshInput();
            }
        }
        else if (UsesCloud)
        {
            StartConversation(ChatProvider.Ollama, lastLocalModel, local);
        }
        else
        {
            current.LocalOptions = local;
            SaveHistory();
        }
    }

    private static void DrawModel(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox picker) return;
        bool edit = e.State.HasFlag(DrawItemState.ComboBoxEdit);
        bool selected = e.State.HasFlag(DrawItemState.Selected);
        Color surface = !edit && selected ? Theme.Selection : Color.White;
        if (Theme.HighContrast) surface = Theme.SystemSurface(surface);
        using var fill = new SolidBrush(surface);
        e.Graphics.FillRectangle(fill, e.Bounds);
        if (e.Index < 0 || e.Index >= picker.Items.Count) return;
        var bounds = Rectangle.Inflate(e.Bounds, -8, 0);
        TextRenderer.DrawText(e.Graphics, picker.GetItemText(picker.Items[e.Index]), picker.Font, bounds, Theme.HighContrast ? Theme.SystemInk(surface) : Theme.Ink,
            TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    private void RestoreWindowPlacement()
    {
        WindowPlacement? saved = placement?.Load();
        if (saved?.SidebarWidth is >= MinimumSidebarWidth and <= 100000)
            preferredSidebarWidth = saved.SidebarWidth.Value;
        Screen screen = Screen.FromPoint(Cursor.Position);
        if (saved is not null)
        {
            Screen previous = Screen.FromRectangle(saved.Bounds);
            if (saved.Bounds.IntersectsWith(previous.WorkingArea)) screen = previous;
        }

        Rectangle workArea = screen.WorkingArea;
        Size intendedMinimum = MinimumSize;
        int sidebarMinimum = SizeFromClientSize(new Size(LogicalToDeviceUnits(MinimumSidebarWidth * 3), 0)).Width;
        MinimumSize = new Size(Math.Min(Math.Max(intendedMinimum.Width, sidebarMinimum), workArea.Width),
            Math.Min(intendedMinimum.Height, workArea.Height));
        Bounds = WindowPlacement.ResolveBounds(workArea, MinimumSize, saved);
        if (saved?.Maximized == true)
        {
            WindowState = FormWindowState.Maximized;
            lastRestorableState = FormWindowState.Maximized;
        }
    }

    private void SaveWindowPlacement()
    {
        if (placement is null) return;
        Rectangle normalBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        bool maximized = WindowState == FormWindowState.Maximized ||
            (WindowState == FormWindowState.Minimized && lastRestorableState == FormWindowState.Maximized);
        placement.Save(WindowPlacement.FromBounds(normalBounds, maximized, preferredSidebarWidth));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel) return;
        SaveWindowPlacement();
        SaveHistory();
        closing = true;
        lifetime.Cancel();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !resourcesDisposed) { closing = true; lifetime.Cancel(); }
        base.Dispose(disposing);
        if (!disposing || resourcesDisposed) return;
        resourcesDisposed = true;
        historyTimer.Dispose();
        streamTimer.Dispose();
        lifetime.Dispose();
        tooltips.Dispose();
        uiFont.Dispose(); brandFont.Dispose(); messageFont.Dispose(); smallFont.Dispose();
    }

    private sealed record ModelChoice(string Name)
    {
        public override string ToString() => Name.Equals(ChatService.DefaultModel, StringComparison.OrdinalIgnoreCase) ? "Qwen3 4B Instruct" : Name;
    }
}
