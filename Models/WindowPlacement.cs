using System.Text.Json.Serialization;

namespace Chatbot.Models;

internal sealed record WindowPlacement(int X, int Y, int Width, int Height, bool Maximized, int? SidebarWidth = null)
{
    [JsonIgnore]
    internal Rectangle Bounds => new(X, Y, Width, Height);

    [JsonIgnore]
    internal bool IsValid => Width is > 0 and <= 100000 && Height is > 0 and <= 100000
        && X is >= -100000 and <= 100000 && Y is >= -100000 and <= 100000;

    internal static WindowPlacement FromBounds(Rectangle bounds, bool maximized, int? sidebarWidth = null) =>
        new(bounds.X, bounds.Y, bounds.Width, bounds.Height, maximized, sidebarWidth);

    internal static Rectangle ResolveBounds(Rectangle workArea, Size minimumSize, WindowPlacement? saved)
    {
        bool restore = saved?.IsValid == true;
        int width = restore ? saved!.Width : (int)Math.Round(workArea.Width * .75);
        int height = restore ? saved!.Height : (int)Math.Round(workArea.Height * .75);
        width = Math.Clamp(width, Math.Min(minimumSize.Width, workArea.Width), workArea.Width);
        height = Math.Clamp(height, Math.Min(minimumSize.Height, workArea.Height), workArea.Height);

        // Keep the saved position when its monitor remains available; otherwise center the saved size.
        bool visible = restore && saved!.Bounds.IntersectsWith(workArea);
        int x = visible ? Math.Clamp(saved!.X, workArea.Left, workArea.Right - width)
            : workArea.Left + (workArea.Width - width) / 2;
        int y = visible ? Math.Clamp(saved!.Y, workArea.Top, workArea.Bottom - height)
            : workArea.Top + (workArea.Height - height) / 2;
        return new Rectangle(x, y, width, height);
    }
}
