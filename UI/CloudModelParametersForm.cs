using System.Globalization;
using Chatbot.Models;

namespace Chatbot.UI;

internal sealed class CloudModelParametersForm : ThemedForm
{
    private readonly TextBox outputInput = new() { Dock = DockStyle.Top, MaxLength = 5, AccessibleName = "Maximum output tokens" };
    private readonly ComboBox effortInput = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Reasoning level" };
    private readonly ChatButton apply = new("Apply", Glyph.None, primary: true) { BackColor = Theme.Canvas, Dock = DockStyle.Fill };
    private readonly ChatProvider provider;
    private readonly string model;
    internal CloudGenerationOptions Options { get; private set; }

    internal CloudModelParametersForm(ChatProvider provider, string model, CloudGenerationOptions options)
    {
        this.provider = provider;
        this.model = model;
        Options = options.For(provider, model);
        Text = "Model parameters";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(540, 310);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;

        var root = new TableLayoutPanel { ColumnCount = 1, RowCount = 6, Dock = DockStyle.Fill, Padding = new Padding(22), Margin = Padding.Empty };
        foreach (int height in new[] { 32, 42, 32, 42 }) root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.Controls.Add(new Label { Text = "Max output tokens (16–16,384, blank = default)", AutoSize = true }, 0, 0);
        root.Controls.Add(outputInput, 0, 1);
        root.Controls.Add(new Label { Text = "Reasoning level", AutoSize = true }, 0, 2);
        effortInput.Items.Add("Model default");
        string[] levels = CloudGenerationOptions.SupportedEfforts(provider, model);
        effortInput.Items.AddRange(levels.Cast<object>().ToArray());
        effortInput.Enabled = levels.Length > 0;
        root.Controls.Add(effortInput, 0, 3);
        root.Controls.Add(new Label
        {
            Text = levels.Length > 0
                ? "Reasoning may use part of the output budget. Higher levels can increase cost and response time."
                : "Reasoning settings are unavailable for this model. Its own defaults will be used.",
            ForeColor = Theme.Muted, Dock = DockStyle.Fill
        }, 0, 4);

        var reset = new ChatButton("Reset defaults", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas, Surface = Theme.Tile };
        var cancel = new ChatButton("Cancel", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas, DialogResult = DialogResult.Cancel };
        var actions = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        actions.Controls.Add(reset, 0, 0);
        actions.Controls.Add(cancel, 1, 0);
        actions.Controls.Add(apply, 2, 0);
        root.Controls.Add(actions, 0, 5);
        Controls.Add(root);

        outputInput.TextChanged += (_, _) => RefreshValidity();
        effortInput.SelectedIndexChanged += (_, _) => RefreshValidity();
        reset.Click += (_, _) => SetFields(CloudGenerationOptions.Default);
        apply.Click += (_, _) =>
        {
            if (!CloudGenerationOptions.TryParse(outputInput.Text, SelectedEffort, provider, model, out var result)) return;
            Options = result;
            DialogResult = DialogResult.OK;
        };
        AcceptButton = apply;
        CancelButton = cancel;
        SetFields(Options);
    }

    private string? SelectedEffort => effortInput.SelectedIndex > 0 ? effortInput.SelectedItem as string : null;
    private void RefreshValidity() => apply.Enabled = CloudGenerationOptions.TryParse(outputInput.Text, SelectedEffort, provider, model, out _);

    private void SetFields(CloudGenerationOptions options)
    {
        outputInput.Text = options.MaxOutputTokens?.ToString(CultureInfo.InvariantCulture) ?? "";
        effortInput.SelectedIndex = options.ReasoningEffort is { } effort ? Math.Max(0, effortInput.Items.IndexOf(effort)) : 0;
    }
}
