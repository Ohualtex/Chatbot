using System.Runtime.InteropServices;

namespace Chatbot.UI;

internal sealed class MarkdownView : TranscriptRichTextBox
{
    private readonly string source;
    private int measuredHeight;

    internal MarkdownView(string source)
    {
        this.source = source;
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        WordWrap = true;
        ScrollBars = RichTextBoxScrollBars.None;
        DetectUrls = false;
        TabStop = false;
        AccessibleName = "Assistant response";
        UpdateDocument();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (source is not null) UpdateDocument();
    }

    private void UpdateDocument()
    {
        ReplaceFormattedText(MarkdownRtf.Render(source, Font.Size));
        measuredHeight = 0;
    }

    internal void RefreshPalette() => UpdateDocument();

    internal int MeasureHeight(int width)
    {
        Width = width;
        // Ask the native rich edit control for the full formatted height, not the visible viewport.
        measuredHeight = 0;
        SendMessage(Handle, 0x0441, IntPtr.Zero, IntPtr.Zero); // EM_REQUESTRESIZE
        return Math.Max(Font.Height + 5, measuredHeight + LogicalToDeviceUnits(4));
    }

    protected override void OnContentsResized(ContentsResizedEventArgs e)
    {
        measuredHeight = e.NewRectangle.Height;
        base.OnContentsResized(e);
    }
}

internal class TranscriptRichTextBox : RichTextBox
{
    internal void ReplaceFormattedText(string rtf)
    {
        int start = SelectionStart;
        int length = SelectionLength;
        bool hasHandle = IsHandleCreated;
        Point position = hasHandle ? TextScrollWindow.GetRichPosition(Handle) : Point.Empty;
        Rtf = rtf;
        Select(start, length);
        if (hasHandle) TextScrollWindow.SetRichPosition(Handle, position);
    }

    protected override void WndProc(ref Message m)
    {
        // The transcript owns vertical scrolling, including when the pointer is over rich text.
        if (m.Msg == 0x020A)
        {
            for (Control? parent = Parent; parent is not null; parent = parent.Parent)
            {
                if (parent is BufferedScrollPanel)
                {
                    SendMessage(parent.Handle, m.Msg, m.WParam, m.LParam);
                    return;
                }
            }
        }
        base.WndProc(ref m);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    protected static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
}
