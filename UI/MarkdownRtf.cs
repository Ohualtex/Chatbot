using System.Text;
using System.Text.RegularExpressions;

namespace Chatbot.UI;

// A deliberately small Markdown subset. All source characters are escaped before entering RTF.
internal static partial class MarkdownRtf
{
    [GeneratedRegex(@"^(#{1,6})[ \t]+(.+)$")]
    private static partial Regex Heading();
    [GeneratedRegex(@"^[ \t]*([-+*]|\d+[.)])[ \t]+(.+)$")]
    private static partial Regex ListItem();
    [GeneratedRegex(@"^\s*(\x60{3,}|~{3,})(.*)$")]
    private static partial Regex Fence();

    internal static string Render(string source, float fontSize)
    {
        int size = (int)Math.Round(fontSize * 2);
        var rtf = new StringBuilder(@"{\rtf1\ansi\ansicpg1252\uc1\deff0{\fonttbl{\f0 Cambria;}{\f1 Consolas;}}");
        rtf.Append(@"{\colortbl;");
        AddColor(Theme.Ink);
        AddColor(Theme.Accent);
        AddColor(Theme.Tile);
        rtf.Append('}');
        string[] lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        string? fence = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            var marker = Fence().Match(line);
            if (fence is not null)
            {
                if (marker.Success && marker.Groups[1].Value[0] == fence[0] &&
                    marker.Groups[1].Length >= fence.Length && string.IsNullOrWhiteSpace(marker.Groups[2].Value))
                {
                    fence = null;
                    continue;
                }
                Paragraph(@"\li180\ri180\cbpat3", Math.Max(20, size - 4));
                rtf.Append(@"\f1\highlight3 ");
                Escape(rtf, line);
                EndParagraph();
                continue;
            }
            if (marker.Success)
            {
                fence = marker.Groups[1].Value;
                continue;
            }
            var heading = Heading().Match(line);
            var item = ListItem().Match(line);
            if (heading.Success)
            {
                Paragraph(@"\sb120\sa100", size + Math.Max(2, 10 - 2 * heading.Groups[1].Length));
                rtf.Append(@"\b ");
                AppendInline(rtf, heading.Groups[2].Value);
            }
            else if (item.Success)
            {
                Paragraph(@"\li380\fi-300\tx380\sa80", size);
                rtf.Append(@"{\cf2 ");
                Escape(rtf, char.IsDigit(item.Groups[1].Value[0]) ? item.Groups[1].Value : "•");
                rtf.Append(@"}\tab ");
                AppendInline(rtf, item.Groups[2].Value);
            }
            else
            {
                Paragraph(line.Length == 0 ? "" : @"\sa40", line.Length == 0 ? Math.Max(12, size / 2) : size);
                AppendInline(rtf, line);
            }
            EndParagraph();
        }
        return rtf.Append('}').ToString();

        void AddColor(Color color) => rtf.Append($@"\red{color.R}\green{color.G}\blue{color.B};");
        void Paragraph(string format, int halfPoints) =>
            rtf.Append(@"\pard\plain\f0\cf1\fs").Append(halfPoints).Append(format).Append(' ');
        void EndParagraph() => rtf.Append(@"\par ");
    }

    private static void AppendInline(StringBuilder target, string text)
    {
        for (int i = 0; i < text.Length;)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length && (text[i + 1] is '\\' or '*' or '_' or (char)96))
            {
                Escape(target, text[++i].ToString());
                i++;
                continue;
            }
            // Unmatched delimiters are left visible rather than silently dropping content.
            int count = c == (char)96 || c is '*' or '_' ? 1 : 0;
            if (count == 1 && c != (char)96 && i + 1 < text.Length && text[i + 1] == c) count = 2;
            if (count > 0)
            {
                string delimiter = new(c, count);
                int end = text.IndexOf(delimiter, i + count, StringComparison.Ordinal);
                bool wordUnderscore = c == '_' && i > 0 && char.IsLetterOrDigit(text[i - 1]);
                if (!wordUnderscore && end > i + count && !char.IsWhiteSpace(text[i + count]) &&
                    !char.IsWhiteSpace(text[end - 1]))
                {
                    target.Append(c == (char)96 ? @"{\f1\highlight3 " : count == 2 ? @"{\b " : @"{\i ");
                    Escape(target, text[(i + count)..end]);
                    target.Append('}');
                    i = end + count;
                    continue;
                }
            }
            Escape(target, c.ToString());
            i++;
        }
    }

    private static void Escape(StringBuilder target, string text)
    {
        foreach (char c in text)
        {
            if (c is '\\' or '{' or '}') target.Append('\\').Append(c);
            else if (c == '\t') target.Append(@"\tab ");
            else if (c >= 32 && c <= 126) target.Append(c);
            else if (c >= 32) target.Append(@"\u").Append(unchecked((short)c)).Append('?');
        }
    }
}
