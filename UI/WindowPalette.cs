using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Chatbot.UI;

// Keep normal color assignments separate from temporary system colors, including controls added after a theme change.
internal sealed class WindowPalette
{
    private readonly Control root;
    private readonly ConditionalWeakTable<Control, Colors> colors = new();
    private bool applying;
    private bool highContrast;

    internal WindowPalette(Control root)
    {
        this.root = root;
        Attach(root);
        Refresh();
    }

    internal void Refresh()
    {
        bool next = Theme.HighContrast;
        if (!highContrast && !next) return;

        highContrast = next;
        ApplyTree(root, reloadRichText: true);
    }

    private void Attach(Control control)
    {
        if (colors.TryGetValue(control, out _)) return;
        var original = new Colors
        {
            Background = ExplicitColor(control, nameof(Control.BackColor), control.BackColor),
            Foreground = ExplicitColor(control, nameof(Control.ForeColor), control.ForeColor)
        };
        colors.Add(control, original);

        control.ControlAdded += (_, e) =>
        {
            if (e.Control is not { } child) return;
            Attach(child);
            if (highContrast) ApplyTree(child, reloadRichText: false);
        };
        control.BackColorChanged += (_, _) => ColorChanged(control, original, background: true);
        control.ForeColorChanged += (_, _) => ColorChanged(control, original, background: false);

        foreach (Control child in control.Controls) Attach(child);
    }

    private static Color ExplicitColor(Control control, string name, Color value) =>
        TypeDescriptor.GetProperties(control)[name]?.ShouldSerializeValue(control) == true ? value : Color.Empty;

    private void ColorChanged(Control control, Colors original, bool background)
    {
        if (applying || control.IsDisposed) return;
        if (background)
            original.Background = ExplicitColor(control, nameof(Control.BackColor), control.BackColor);
        else
            original.Foreground = ExplicitColor(control, nameof(Control.ForeColor), control.ForeColor);
        if (highContrast) ApplyTree(control, reloadRichText: false);
    }

    private void ApplyTree(Control control, bool reloadRichText)
    {
        if (applying || control.IsDisposed) return;

        applying = true;
        try { Apply(control, reloadRichText); }
        finally { applying = false; }
    }

    private void Apply(Control control, bool reloadRichText)
    {
        if (!colors.TryGetValue(control, out var original) || control.IsDisposed) return;

        Color background = highContrast ? Theme.SystemSurface(original.Background) : original.Background;
        if (!original.Background.IsEmpty && control.BackColor != background)
            control.BackColor = background;

        Color foreground = highContrast ? Theme.SystemInk(control.BackColor) : original.Foreground;
        if (!original.Foreground.IsEmpty && control.ForeColor != foreground)
            control.ForeColor = foreground;

        if (reloadRichText)
        {
            if (control is MarkdownView markdown) markdown.RefreshPalette();
            else if (control is CodeBlockView code) code.RefreshPalette();
            control.Invalidate();
        }

        foreach (Control child in control.Controls) Apply(child, reloadRichText);
    }

    private sealed class Colors
    {
        internal Color Background;
        internal Color Foreground;
    }
}
