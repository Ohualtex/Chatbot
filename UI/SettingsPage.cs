using System.Globalization;
using Chatbot.Models;

namespace Chatbot.UI;

internal sealed class SettingsPage : Panel
{
    private readonly ComboBox provider = SettingsSection.Picker("Chat provider");
    private readonly TextBox modelInput = SettingsSection.TextField("Cloud model ID", 128);
    private readonly TextBox keyInput = SettingsSection.TextField("Cloud API key", 512);
    private readonly SettingsSection connection = new();
    private readonly SettingsSection local = new();
    private readonly SettingsSection cloud = new();
    private readonly BufferedScrollPanel viewport = new() { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, BackColor = Theme.Canvas };
    private readonly ChatButton apply = new("Apply", Glyph.None, primary: true) { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
    private readonly ChatButton connectionTab = new("Providers & models", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
    private readonly ChatButton parametersTab = new("Model parameters", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
    private readonly SettingsModelParameters parameters;
    private readonly Label validation = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted,
        Margin = new Padding(0, 5, 8, 0), AutoEllipsis = true
    };
    private readonly Dictionary<ChatProvider, CloudDraft> drafts = [];
    private readonly Font headingFont = new("Segoe UI", 18f, FontStyle.Bold);
    private readonly Font sectionFont = new("Segoe UI", 14f, FontStyle.Bold);
    private ChatProvider activeProvider;
    private bool showingParameters;
    private bool loadingProvider;
    private bool fitting;

    internal event EventHandler? CloseRequested;
    internal event EventHandler? ApplyRequested;
    internal ChatProvider Provider => activeProvider;
    internal string CloudModel => modelInput.Text.Trim();
    internal string ApiKey => keyInput.Text.Trim();
    internal OllamaOptions LocalOptions => parameters.TryGetLocal(out var options) ? options : OllamaOptions.Default;
    internal CloudGenerationOptions CloudOptions => parameters.TryGetCloud(out var options) ? options : CloudGenerationOptions.Default;

    internal SettingsPage(ChatProvider selectedProvider, string localModel, Func<ChatProvider, CloudSettings> getCloudSettings,
        Func<Task> refresh, Func<string> getState, OllamaOptions localOptions,
        Func<ChatProvider, CloudGenerationOptions> getCloudOptions, Font uiFont, Font smallFont)
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        Font = uiFont;
        keyInput.UseSystemPasswordChar = true;
        parameters = new SettingsModelParameters(localOptions, uiFont, smallFont) { Visible = false };
        connection.Font = local.Font = cloud.Font = uiFont;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(24, 18, 24, 14), Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        var tabsHeight = new RowStyle(SizeType.Absolute, 54);
        root.RowStyles.Add(tabsHeight);
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var actionsHeight = new RowStyle(SizeType.Absolute, 54);
        root.RowStyles.Add(actionsHeight);

        var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var back = new ChatButton("", Glyph.Back) { AccessibleName = "Back to conversation", Dock = DockStyle.Fill, BackColor = Theme.Canvas, IconSize = 21, Margin = new Padding(0, 3, 8, 9) };
        back.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        heading.Controls.Add(back, 0, 0);
        heading.Controls.Add(new Label { Text = "Settings", Dock = DockStyle.Fill, Font = headingFont,
            TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 0, 6) }, 1, 0);
        root.Controls.Add(heading, 0, 0);

        var tabRow = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var tabs = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        tabRow.Controls.Add(tabs);
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        connectionTab.Margin = new Padding(0, 4, 4, 10);
        parametersTab.Margin = new Padding(4, 4, 0, 10);
        tabs.Controls.Add(connectionTab, 0, 0);
        tabs.Controls.Add(parametersTab, 1, 0);
        root.Controls.Add(tabRow, 0, 1);

        connection.AddText("Connection", sectionFont, Theme.Ink, 12);
        foreach (var option in Enum.GetValues<ChatProvider>())
            provider.Items.Add(new ProviderChoice(option));
        connection.AddField("Chat provider", provider);
        connection.Controls.Add(local);
        connection.Controls.Add(cloud);

        local.AddText("Ollama endpoint", uiFont, Theme.Ink, 5);
        local.AddText("http://127.0.0.1:11434", smallFont, Theme.Muted, 12);
        local.AddText("Model", uiFont, Theme.Ink, 5);
        local.AddText(localModel, smallFont, Theme.Muted, 12);
        var status = local.AddText(getState(), smallFont, Theme.Muted, 8);
        var refreshButton = new ChatButton("Refresh connection", Glyph.None)
        {
            Size = new Size(190, 40), BackColor = Theme.Canvas, Surface = Theme.Tile, Margin = Padding.Empty
        };
        refreshButton.Click += async (_, _) =>
        {
            refreshButton.Enabled = false;
            status.Text = "Checking…";
            await refresh();
            if (IsDisposed) return;
            status.Text = getState();
            refreshButton.Enabled = true;
        };
        local.Controls.Add(refreshButton);

        cloud.AddField("Model ID", modelInput);
        cloud.AddField("API key", keyInput);
        var disclosure = cloud.AddText("", smallFont, Theme.Muted, 12);

        viewport.Controls.Add(connection);
        viewport.Controls.Add(parameters);
        root.Controls.Add(new ThemedScrollHost(viewport, "Scroll settings"), 0, 2);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var cancelColumn = new ColumnStyle(SizeType.Absolute, 112);
        var applyColumn = new ColumnStyle(SizeType.Absolute, 112);
        actions.ColumnStyles.Add(cancelColumn);
        actions.ColumnStyles.Add(applyColumn);
        var cancel = new ChatButton("Cancel", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        cancel.Margin = apply.Margin = new Padding(4, 8, 0, 0);
        cancel.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        apply.Click += (_, _) => { if (IsValid()) ApplyRequested?.Invoke(this, EventArgs.Empty); };
        validation.Font = smallFont;
        actions.Controls.Add(validation, 0, 0);
        actions.Controls.Add(cancel, 1, 0);
        actions.Controls.Add(apply, 2, 0);
        root.Controls.Add(actions, 0, 3);
        Controls.Add(root);

        tabRow.SizeChanged += (_, _) => FitNavigation();
        foreach (var button in new[] { connectionTab, parametersTab, cancel, apply })
        {
            button.FontChanged += (_, _) => FitNavigation();
            button.DpiChangedAfterParent += (_, _) => FitNavigation();
        }
        FitNavigation();

        void FitNavigation()
        {
            int tabWidth = Math.Max(connectionTab.MeasureLabelWidth(), parametersTab.MeasureLabelWidth());
            int margins = connectionTab.Margin.Horizontal + parametersTab.Margin.Horizontal;
            int desired = Math.Max(LogicalToDeviceUnits(430), 2 * tabWidth + margins);
            tabs.Bounds = new Rectangle(0, 0, Math.Min(tabRow.ClientSize.Width, desired), tabRow.ClientSize.Height);
            int tabHeight = Math.Max(connectionTab.Font.Height + connectionTab.Margin.Vertical,
                parametersTab.Font.Height + parametersTab.Margin.Vertical) + LogicalToDeviceUnits(10);
            if (tabsHeight.Height != Math.Max(54, tabHeight)) tabsHeight.Height = Math.Max(54, tabHeight);

            int actionWidth = Math.Max(cancel.MeasureLabelWidth() + cancel.Margin.Horizontal,
                apply.MeasureLabelWidth() + apply.Margin.Horizontal);
            actionWidth = Math.Max(112, actionWidth);
            if (cancelColumn.Width != actionWidth) cancelColumn.Width = applyColumn.Width = actionWidth;
            int actionHeight = Math.Max(cancel.Font.Height + cancel.Margin.Vertical,
                apply.Font.Height + apply.Margin.Vertical) + LogicalToDeviceUnits(10);
            if (actionsHeight.Height != Math.Max(54, actionHeight)) actionsHeight.Height = Math.Max(54, actionHeight);
        }

        connectionTab.Click += (_, _) => SwitchTab(false);
        parametersTab.Click += (_, _) => SwitchTab(true);
        viewport.ClientSizeChanged += (_, _) => FitContent();
        connection.SizeChanged += (_, _) => FitContent();
        parameters.SizeChanged += (_, _) => FitContent();
        provider.SelectedIndexChanged += (_, _) => LoadProvider(((ProviderChoice)provider.SelectedItem!).Provider);
        modelInput.TextChanged += (_, _) =>
        {
            if (loadingProvider) return;
            parameters.UpdateCloudModel(CloudModel);
            UpdateApply();
        };
        keyInput.TextChanged += (_, _) => UpdateApply();
        parameters.Changed += (_, _) => UpdateApply();
        var choices = provider.Items.Cast<ProviderChoice>().ToArray();
        provider.SelectedIndex = Array.FindIndex(choices, item => item.Provider == selectedProvider);
        SwitchTab(false);

        void LoadProvider(ChatProvider next)
        {
            if (activeProvider != ChatProvider.Ollama)
                drafts[activeProvider] = new CloudDraft(modelInput.Text, keyInput.Text, parameters.CloudOutput, parameters.SelectedEffort);
            loadingProvider = true;
            activeProvider = next;
            try
            {
                bool isCloud = next != ChatProvider.Ollama;
                local.Visible = !isCloud;
                cloud.Visible = isCloud;
                if (!isCloud)
                {
                    modelInput.Clear();
                    keyInput.Clear();
                    parameters.SelectLocal();
                }
                else
                {
                    if (!drafts.TryGetValue(next, out var draft))
                    {
                        var saved = getCloudSettings(next);
                        var options = getCloudOptions(next).For(next, saved.Model);
                        draft = new CloudDraft(saved.Model, saved.ApiKey ?? "",
                            options.MaxOutputTokens?.ToString(CultureInfo.InvariantCulture) ?? "", options.ReasoningEffort);
                    }

                    modelInput.Text = draft.Model;
                    keyInput.Text = draft.Key;
                    parameters.SetCloud(next, CloudModel, draft.Output, draft.Effort);
                    disclosure.Text = $"Messages and context are sent to {next.DisplayName()}. API usage may incur charges. The API key is kept for this session.";
                }
            }
            finally { loadingProvider = false; }
            UpdateApply();
            FitContent();
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && !provider.DroppedDown && !parameters.HasOpenPicker)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void SwitchTab(bool showParameters)
    {
        showingParameters = showParameters;
        ThemedScrollHost.ScrollTo(viewport, Point.Empty);
        connection.Visible = !showParameters;
        parameters.Visible = showParameters;
        connectionTab.Surface = showParameters ? Theme.Sidebar : Theme.Selection;
        parametersTab.Surface = showParameters ? Theme.Selection : Theme.Sidebar;
        connectionTab.Invalidate();
        parametersTab.Invalidate();
        FitContent();
    }

    private void FitContent()
    {
        if (fitting || viewport.ClientSize.Width <= 0) return;
        fitting = true;
        try
        {
            var section = showingParameters ? parameters : connection;
            // Leave space for the scrollbar so appearing or disappearing does not rewrap the controls.
            int width = Math.Max(1, Math.Min(LogicalToDeviceUnits(620), viewport.ClientSize.Width - SystemInformation.VerticalScrollBarWidth));
            section.FitWidth(width);
            viewport.AutoScrollMinSize = new Size(0, section.Height);
        }
        finally { fitting = false; }
    }

    private bool IsValid() => Provider == ChatProvider.Ollama
        ? parameters.TryGetLocal(out _)
        : CloudModel.Length > 0 && ApiKey.Length > 0 && ApiKey.All(c => c is >= '!' and <= '~') && parameters.TryGetCloud(out _);

    private void UpdateApply()
    {
        if (loadingProvider) return;

        apply.Enabled = IsValid();
        validation.Text = apply.Enabled ? "" : Provider != ChatProvider.Ollama
            && (CloudModel.Length == 0 || ApiKey.Length == 0 || ApiKey.Any(c => c is < '!' or > '~'))
                ? "Enter a model ID and a valid API key."
                : "Check the values in Model parameters.";
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        headingFont.Dispose();
        sectionFont.Dispose();
    }

    private sealed record CloudDraft(string Model, string Key, string Output, string? Effort);
    private sealed record ProviderChoice(ChatProvider Provider)
    {
        public override string ToString() => $"{Provider.DisplayName()} • {(Provider == ChatProvider.Ollama ? "Local" : "Cloud")}";
    }
}
