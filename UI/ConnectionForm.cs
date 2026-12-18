using Chatbot.Models;

namespace Chatbot.UI;

internal sealed class ConnectionForm : ThemedForm
{
    private readonly ComboBox provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, AccessibleName = "Provider" };
    private readonly TextBox modelInput = new() { Dock = DockStyle.Top, MaxLength = 128, AccessibleName = "Cloud model ID" };
    private readonly TextBox keyInput = new() { Dock = DockStyle.Top, MaxLength = 512, UseSystemPasswordChar = true, AccessibleName = "Cloud API key" };

    internal ChatProvider Provider => (provider.SelectedItem as ProviderChoice)?.Provider ?? ChatProvider.Ollama;
    internal string CloudModel => modelInput.Text.Trim();
    internal string ApiKey => keyInput.Text.Trim();
    internal OllamaOptions LocalOptions { get; private set; }
    private readonly Func<ChatProvider, CloudGenerationOptions>? getCloudOptions;
    private readonly Dictionary<ChatProvider, CloudGenerationOptions> cloudOptionDrafts = [];
    internal CloudGenerationOptions CloudOptions => CloudDraft().For(Provider, CloudModel);

    internal ConnectionForm(ChatProvider selectedProvider, string localModel, string localState,
        Func<ChatProvider, CloudSettings> getCloudSettings, Func<Task> refresh, Func<string> getState, OllamaOptions? localOptions = null, Func<ChatProvider, CloudGenerationOptions>? getCloudOptions = null)
    {
        LocalOptions = localOptions ?? OllamaOptions.Default;
        this.getCloudOptions = getCloudOptions;
        Text = "Settings";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(510, 465);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;

        var root = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, Dock = DockStyle.Fill, Padding = new Padding(22), Margin = Padding.Empty };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.Controls.Add(new Label { Text = "Chat provider", AutoSize = true }, 0, 0);
        var providers = new[] { ChatProvider.Ollama, ChatProvider.OpenAi, ChatProvider.Anthropic, ChatProvider.Gemini };
        foreach (var item in providers) provider.Items.Add(new ProviderChoice(item));
        root.Controls.Add(provider, 0, 1);

        var details = new Panel { Dock = DockStyle.Fill };
        var local = CreateDetails(32, 34, 34, 46, 46);
        local.Controls.Add(new Label { Text = "Endpoint: http://127.0.0.1:11434", AutoSize = true }, 0, 0);
        local.Controls.Add(new Label { Text = $"Model: {localModel}", AutoSize = true }, 0, 1);
        var status = new Label { Text = localState, AutoSize = true, ForeColor = Theme.Muted };
        local.Controls.Add(status, 0, 2);
        var refreshButton = CreateButton("Refresh connection");
        refreshButton.Click += async (_, _) =>
        {
            refreshButton.Enabled = false;
            status.Text = "Checking…";
            await refresh();
            if (IsDisposed) return;
            status.Text = getState();
            refreshButton.Enabled = true;
        };
        local.Controls.Add(refreshButton, 0, 3);
        var parametersButton = CreateButton("Model parameters…");
        parametersButton.Margin = new Padding(0, 6, 0, 0);
        parametersButton.Click += (_, _) =>
        {
            using var dialog = new ModelParametersForm(LocalOptions) { Font = Font };
            if (dialog.ShowDialog(this) == DialogResult.OK) LocalOptions = dialog.Options;
        };
        local.Controls.Add(parametersButton, 0, 4);

        var cloud = CreateDetails(31, 41, 31, 41, 42, 104);
        cloud.Controls.Add(new Label { Text = "Model ID", AutoSize = true }, 0, 0);
        cloud.Controls.Add(modelInput, 0, 1);
        cloud.Controls.Add(new Label { Text = "API key", AutoSize = true }, 0, 2);
        cloud.Controls.Add(keyInput, 0, 3);
        var disclosure = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted };
        var cloudParameters = CreateButton("Model parameters…");
        cloudParameters.Margin = new Padding(0, 0, 0, 4);
        cloudParameters.Click += (_, _) =>
        {
            using var dialog = new CloudModelParametersForm(Provider, CloudModel, CloudOptions) { Font = Font };
            if (dialog.ShowDialog(this) == DialogResult.OK) cloudOptionDrafts[Provider] = dialog.Options;
        };
        cloud.Controls.Add(cloudParameters, 0, 4);
        cloud.Controls.Add(disclosure, 0, 5);
        details.Controls.Add(local);
        details.Controls.Add(cloud);
        root.Controls.Add(details, 0, 2);

        var apply = new ChatButton("Apply", Glyph.None, primary: true) { BackColor = Theme.Canvas, Dock = DockStyle.Right, Width = 126 };
        var cancel = new ChatButton("Cancel", Glyph.None) { BackColor = Theme.Canvas, Dock = DockStyle.Left, Width = 126, DialogResult = DialogResult.Cancel };
        var actions = new Panel { Dock = DockStyle.Fill };
        actions.Controls.Add(apply);
        actions.Controls.Add(cancel);
        root.Controls.Add(actions, 0, 3);
        AcceptButton = apply;
        CancelButton = cancel;
        apply.Click += (_, _) => DialogResult = DialogResult.OK;

        void UpdateFields()
        {
            bool useCloud = Provider != ChatProvider.Ollama;
            cloud.Visible = useCloud;
            local.Visible = !useCloud;
            cloudParameters.Enabled = useCloud && CloudModel.Length > 0;
            apply.Enabled = !useCloud || (CloudModel.Length > 0 && ApiKey.Length > 0 && ApiKey.All(c => c is >= '!' and <= '~'));
        }

        provider.SelectedIndexChanged += (_, _) =>
        {
            if (Provider == ChatProvider.Ollama)
            {
                modelInput.Clear();
                keyInput.Clear();
            }
            else
            {
                var saved = getCloudSettings(Provider);
                modelInput.Text = saved.Model;
                keyInput.Text = saved.ApiKey ?? "";
                disclosure.Text = $"Messages and conversation context are sent to {Provider.DisplayName()}. API usage may incur charges. The key is kept for this session.";
            }
            UpdateFields();
        };
        modelInput.TextChanged += (_, _) => UpdateFields();
        keyInput.TextChanged += (_, _) => UpdateFields();
        provider.SelectedIndex = Array.IndexOf(providers, selectedProvider);
        Controls.Add(root);
    }

    private CloudGenerationOptions CloudDraft()
    {
        if (!cloudOptionDrafts.TryGetValue(Provider, out var options))
            cloudOptionDrafts[Provider] = options = getCloudOptions?.Invoke(Provider) ?? CloudGenerationOptions.Default;
        return options;
    }

    private sealed record ProviderChoice(ChatProvider Provider)
    {
        public override string ToString() => $"{Provider.DisplayName()} • {(Provider == ChatProvider.Ollama ? "Local" : "Cloud")}";
    }

    private static TableLayoutPanel CreateDetails(params int[] heights)
    {
        var details = new TableLayoutPanel { ColumnCount = 1, RowCount = heights.Length, Dock = DockStyle.Fill, Margin = Padding.Empty };
        foreach (int height in heights) details.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        return details;
    }

    private static ChatButton CreateButton(string text) => new(text, Glyph.None)
    {
        Surface = Theme.Sidebar,
        BackColor = Theme.Canvas,
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
    };
}
