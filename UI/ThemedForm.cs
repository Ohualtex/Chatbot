using System.Runtime.InteropServices;

namespace Chatbot.UI;

// Keep the native title bar and window management; tint only its DWM colors.
internal class ThemedForm : Form
{
    private const int BorderColor = 34;
    private const int CaptionColor = 35;
    private const int TextColor = 36;
    private const int DefaultColor = unchecked((int)0xFFFFFFFF);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyChrome(Form.ActiveForm == this);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        ApplyChrome(active: true);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        ApplyChrome(active: false);
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyChrome(Form.ActiveForm == this);
    }

    private void ApplyChrome(bool active)
    {
        // Older Windows builds do not support per-window caption colors.
        if (!IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;

        SetColor(CaptionColor, active ? Theme.Caption : Theme.InactiveCaption);
        SetColor(TextColor, active ? Theme.Ink : Theme.Muted);
        SetColor(BorderColor, active ? Theme.CaptionBorder : Theme.Border);
    }

    private void SetColor(int attribute, Color color)
    {
        int value = SystemInformation.HighContrast ? DefaultColor : ColorTranslator.ToWin32(color);
        // A rejected optional attribute leaves the system's caption styling in place.
        _ = DwmSetWindowAttribute(Handle, attribute, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
