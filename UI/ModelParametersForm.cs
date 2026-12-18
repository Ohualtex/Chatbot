using System.Globalization;
using Chatbot.Models;

namespace Chatbot.UI;

internal sealed class ModelParametersForm : ThemedForm
{
    private readonly TextBox contextInput = new() { Dock = DockStyle.Top, MaxLength = 5, AccessibleName = "Context length" };
    private readonly TextBox temperatureInput = new() { Dock = DockStyle.Top, MaxLength = 8, AccessibleName = "Temperature" };
    private readonly TextBox outputInput = new() { Dock = DockStyle.Top, MaxLength = 5, AccessibleName = "Maximum output tokens" };
    private readonly ChatButton apply = new("Apply", Glyph.None, primary: true) { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
    internal OllamaOptions Options { get; private set; }

    internal ModelParametersForm(OllamaOptions options)
    {
        Options = options;
        Text = "Model parameters";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(540, 390);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;

        var root = new TableLayoutPanel { ColumnCount = 1, RowCount = 8, Dock = DockStyle.Fill, Padding = new Padding(22), Margin = Padding.Empty };
        foreach (int height in new[] { 32, 42, 32, 42, 32, 42 })
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.Controls.Add(new Label { Text = "Context length (1,024–32,768 tokens)", AutoSize = true }, 0, 0);
        root.Controls.Add(contextInput, 0, 1);
        root.Controls.Add(new Label { Text = "Temperature (0–2, blank = model default)", AutoSize = true }, 0, 2);
        root.Controls.Add(temperatureInput, 0, 3);
        root.Controls.Add(new Label { Text = "Max output tokens (1–16,384, blank = default)", AutoSize = true }, 0, 4);
        root.Controls.Add(outputInput, 0, 5);
        root.Controls.Add(new Label
        {
            Text = "Larger context lengths may use more memory. Lower temperature makes replies less variable. Changes apply to this conversation.",
            Dock = DockStyle.Fill, ForeColor = Theme.Muted
        }, 0, 6);

        var reset = new ChatButton("Reset defaults", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas, Surface = Theme.Tile };
        var cancel = new ChatButton("Cancel", Glyph.None) { Dock = DockStyle.Fill, BackColor = Theme.Canvas, DialogResult = DialogResult.Cancel };
        var actions = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        actions.Controls.Add(reset, 0, 0);
        actions.Controls.Add(cancel, 1, 0);
        actions.Controls.Add(apply, 2, 0);
        root.Controls.Add(actions, 0, 7);
        Controls.Add(root);

        contextInput.TextChanged += (_, _) => RefreshValidity();
        temperatureInput.TextChanged += (_, _) => RefreshValidity();
        outputInput.TextChanged += (_, _) => RefreshValidity();
        reset.Click += (_, _) => SetFields(OllamaOptions.Default);
        apply.Click += (_, _) =>
        {
            if (!OllamaOptions.TryParse(contextInput.Text, temperatureInput.Text, outputInput.Text, out var result)) return;
            Options = result;
            DialogResult = DialogResult.OK;
        };
        AcceptButton = apply;
        CancelButton = cancel;
        SetFields(options);
    }

    private void RefreshValidity() => apply.Enabled = OllamaOptions.TryParse(contextInput.Text, temperatureInput.Text, outputInput.Text, out _);

    private void SetFields(OllamaOptions options)
    {
        contextInput.Text = options.ContextLength.ToString(CultureInfo.InvariantCulture);
        temperatureInput.Text = options.Temperature?.ToString(CultureInfo.CurrentCulture) ?? "";
        outputInput.Text = options.MaxOutputTokens?.ToString(CultureInfo.InvariantCulture) ?? "";
    }
}
