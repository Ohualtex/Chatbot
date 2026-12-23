using System.Text;

namespace Chatbot.UI;

internal static class CodeRtf
{
    internal static string Render(string source, string language, float fontSize)
    {
        var rtf = new StringBuilder(@"{\rtf1\ansi\ansicpg1252\uc1\deff0{\fonttbl{\f0 Consolas;}}{\colortbl;");
        bool contrast = Theme.HighContrast;
        foreach (Color tokenColor in new[] { Theme.Ink, Theme.SyntaxKeyword, Theme.SyntaxString, Theme.SyntaxComment,
            Theme.SyntaxNumber, Theme.SyntaxVariable })
        {
            Color color = contrast ? SystemColors.ControlText : tokenColor;
            rtf.Append($@"\red{color.R}\green{color.G}\blue{color.B};");
        }
        rtf.Append(@"}\pard\plain\f0\cf1\fs").Append((int)Math.Round(fontSize * 2)).Append(' ');

        int position = 0;
        foreach (var token in CodeSyntax.Tokenize(source, language))
        {
            Escape(source.AsSpan(position, token.Start - position));
            rtf.Append(@"{\cf").Append((int)token.Kind + 2).Append(' ');
            Escape(source.AsSpan(token.Start, token.Length));
            rtf.Append('}');
            position = token.Start + token.Length;
        }
        Escape(source.AsSpan(position));
        return rtf.Append('}').ToString();

        void Escape(ReadOnlySpan<char> text)
        {
            foreach (char c in text)
            {
                if (c is '\\' or '{' or '}') rtf.Append('\\').Append(c);
                else if (c == '\n') rtf.Append(@"\par ");
                else if (c == '\t') rtf.Append(@"\tab ");
                else if (c is >= ' ' and <= '~') rtf.Append(c);
                else if (c >= 32) rtf.Append(@"\u").Append(unchecked((short)c)).Append('?');
            }
        }
    }
}
