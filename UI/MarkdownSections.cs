using System.Text.RegularExpressions;

namespace Chatbot.UI;

internal sealed record MarkdownSection(string Text, string? Language)
{
    internal bool IsCode => Language is not null;
}

internal static partial class MarkdownSections
{
    [GeneratedRegex(@"^\s*(\x60{3,}|~{3,})(.*)$")]
    private static partial Regex Fence();

    internal static IReadOnlyList<MarkdownSection> Parse(string source)
    {
        string[] lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var result = new List<MarkdownSection>();
        var buffer = new List<string>();
        string? fence = null;
        string language = "";
        foreach (string line in lines)
        {
            var marker = Fence().Match(line);
            if (fence is not null)
            {
                if (marker.Success && marker.Groups[1].Value[0] == fence[0] &&
                    marker.Groups[1].Length >= fence.Length && string.IsNullOrWhiteSpace(marker.Groups[2].Value))
                {
                    result.Add(new MarkdownSection(string.Join("\n", buffer), language));
                    buffer.Clear();
                    fence = null;
                }
                else buffer.Add(line);
            }
            else if (marker.Success)
            {
                FlushProse();
                fence = marker.Groups[1].Value;
                string info = marker.Groups[2].Value.Trim();
                language = info.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            }
            else buffer.Add(line);
        }

        if (fence is not null) result.Add(new MarkdownSection(string.Join("\n", buffer), language));
        else FlushProse();
        if (result.Count == 0) result.Add(new MarkdownSection("", null));
        return result;

        void FlushProse()
        {
            string text = string.Join("\n", buffer).Trim('\n');
            if (!string.IsNullOrWhiteSpace(text)) result.Add(new MarkdownSection(text, null));
            buffer.Clear();
        }
    }
}
