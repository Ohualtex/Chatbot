using System.Runtime.InteropServices;

namespace Chatbot.UI;

// Native EDIT reports vertical positions in visual lines. Rich Edit's horizontal position is in pixels.
internal sealed class TextScrollWindow : NativeWindow
{
    private const int GetScrollPosition = 0x04DD;
    private const int SetScrollPosition = 0x04DE;
    private const int LineScroll = 0x00B6;
    private const int MouseWheel = 0x020A;
    private const int Paint = 0x000F;
    private const int NonClientPaint = 0x0085;
    private const int HorizontalScroll = 0x0114;
    private const int VerticalScroll = 0x0115;
    private readonly int bar;
    private readonly Action changed;

    internal TextScrollWindow(Control control, bool horizontal, Action changed)
    {
        bar = horizontal ? 0 : 1;
        this.changed = changed;
        control.HandleCreated += (_, _) => Attach();
        control.HandleDestroyed += (_, _) => ReleaseHandle();
        if (control.IsHandleCreated) Attach();

        void Attach()
        {
            AssignHandle(control.Handle);
            changed();
        }
    }

    internal ScrollRange Read()
    {
        if (Handle == IntPtr.Zero) return default;

        var info = new ScrollInfo { Size = (uint)Marshal.SizeOf<ScrollInfo>(), Mask = 0x7 };
        if (!GetScrollInfo(Handle, bar, ref info)) return default;

        int page = Math.Max(1, (int)info.Page);
        return new ScrollRange(info.Position - info.Minimum, page,
            Math.Max(0, info.Maximum - info.Minimum - page + 1));
    }

    internal void MoveTo(int offset)
    {
        if (Handle == IntPtr.Zero) return;

        if (bar == 0)
        {
            Point position = GetRichPosition(Handle);
            SetRichPosition(Handle, new Point(offset, position.Y));
        }
        else
        {
            SendMessage(Handle, LineScroll, IntPtr.Zero, (IntPtr)(offset - Read().Offset));
        }
    }

    internal static Point GetRichPosition(IntPtr handle)
    {
        var position = new NativePoint();
        SendMessage(handle, GetScrollPosition, IntPtr.Zero, ref position);
        return new Point(position.X, position.Y);
    }

    internal static void SetRichPosition(IntPtr handle, Point point)
    {
        var position = new NativePoint { X = point.X, Y = point.Y };
        SendMessage(handle, SetScrollPosition, IntPtr.Zero, ref position);
    }

    internal void ForwardMouseWheel(int delta)
    {
        if (Handle != IntPtr.Zero)
            SendMessage(Handle, MouseWheel, (IntPtr)(delta << 16), IntPtr.Zero);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg is Paint or NonClientPaint or HorizontalScroll or VerticalScroll or MouseWheel)
            changed();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScrollInfo
    {
        internal uint Size;
        internal uint Mask;
        internal int Minimum;
        internal int Maximum;
        internal uint Page;
        internal int Position;
        internal int TrackPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        internal int X;
        internal int Y;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetScrollInfo(IntPtr window, int bar, ref ScrollInfo info);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, ref NativePoint position);
}

internal readonly record struct ScrollRange(int Offset, int Page, int Maximum);
