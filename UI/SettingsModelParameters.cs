using System.Globalization;
using Chatbot.Models;

namespace Chatbot.UI;

internal sealed class SettingsModelParameters : SettingsSection
{
    private readonly SettingsSection local = new();
    private readonly SettingsSection cloud = new();
    private readonly TextBox context = TextField("Context length", 5);
    private readonly TextBox temperature = TextField("Temperature", 8);
    private readonly TextBox localOutput = TextField("Maximum local output tokens", 5);
    private readonly TextBox cloudOutput = TextField("Maximum cloud output tokens", 5);
    private readonly ComboBox effort = Picker("Reasoning level");
    private readonly Label effortHint;
    private ChatProvider provider;
    private string model = "";

    internal event EventHandler? Changed;
    internal bool HasOpenPicker => effort.DroppedDown;
    internal string CloudOutput => cloudOutput.Text;
    internal string? SelectedEffort => effort.SelectedIndex > 0 ? effort.SelectedItem as string : null;

    internal SettingsModelParameters(OllamaOptions localOptions, Font uiFont, Font smallFont)
    {
        Font = local.Font = cloud.Font = uiFont;
        AddText("Model parameters are saved per conversation.", smallFont, Theme.Muted, 16);
        local.AddField("Context length (1,024–32,768 tokens)", context);
        local.AddField("Temperature (0–2, blank = model default)", temperature);
        local.AddField("Max output tokens (1–16,384, blank = default)", localOutput);
        local.AddText("Larger context lengths may use more memory.", smallFont, Theme.Muted, 16);
        cloud.AddField("Max output tokens (16–16,384, blank = default)", cloudOutput);
        cloud.AddField("Reasoning level", effort);
        effortHint = cloud.AddText("", smallFont, Theme.Muted, 16);

        Controls.Add(local);
        Controls.Add(cloud);
        var reset = new ChatButton("Reset defaults", Glyph.None)
        {
            Size = new Size(170, 40), BackColor = Theme.Canvas, Surface = Theme.Tile, Margin = Padding.Empty
        };
        reset.Click += (_, _) =>
        {
            if (provider == ChatProvider.Ollama) SetLocal(OllamaOptions.Default);
            else SetCloud(provider, model, "", null);
        };
        Controls.Add(reset);
        SetLocal(localOptions);
        foreach (var input in new[] { context, temperature, localOutput, cloudOutput })
            input.TextChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        effort.SelectedIndexChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void SelectLocal()
    {
        provider = ChatProvider.Ollama;
        local.Visible = true;
        cloud.Visible = false;
    }

    internal void SetCloud(ChatProvider selected, string modelId, string output, string? selectedEffort)
    {
        provider = selected;
        model = modelId;
        local.Visible = false;
        cloud.Visible = true;
        cloudOutput.Text = output;
        UpdateCloudModel(modelId, selectedEffort);
    }

    internal void UpdateCloudModel(string modelId)
    {
        if (model != modelId) UpdateCloudModel(modelId, SelectedEffort);
    }

    private void UpdateCloudModel(string modelId, string? previous)
    {
        model = modelId;
        var levels = CloudGenerationOptions.SupportedEfforts(provider, model);
        effort.BeginUpdate();
        try
        {
            effort.Items.Clear();
            effort.Items.Add("Model default");
            effort.Items.AddRange(levels);
            effort.Enabled = levels.Length > 0;
            effort.SelectedIndex = previous is not null ? Math.Max(0, effort.Items.IndexOf(previous)) : 0;
        }
        finally { effort.EndUpdate(); }
        effortHint.Text = levels.Length > 0
            ? "Higher reasoning levels can increase response time and use part of the output budget."
            : "This model uses its default reasoning level.";
    }

    internal bool TryGetLocal(out OllamaOptions options) =>
        OllamaOptions.TryParse(context.Text, temperature.Text, localOutput.Text, out options);

    internal bool TryGetCloud(out CloudGenerationOptions options) =>
        CloudGenerationOptions.TryParse(cloudOutput.Text, SelectedEffort, provider, model, out options);

    private void SetLocal(OllamaOptions options)
    {
        context.Text = options.ContextLength.ToString(CultureInfo.InvariantCulture);
        temperature.Text = options.Temperature?.ToString(CultureInfo.CurrentCulture) ?? "";
        localOutput.Text = options.MaxOutputTokens?.ToString(CultureInfo.InvariantCulture) ?? "";
    }
}
