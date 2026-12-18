using System.Text.RegularExpressions;

namespace Chatbot.UI;

internal enum CodeTokenKind { Keyword, String, Comment, Number, Variable }
internal readonly record struct CodeToken(int Start, int Length, CodeTokenKind Kind);

// Lightweight lexical highlighting, not a compiler or language server.
internal static partial class CodeSyntax
{
    private static readonly Dictionary<string, Profile> Languages = CreateProfiles();

    [GeneratedRegex(@"\G(?:0[xX][0-9a-fA-F_]+|0[bB][01_]+|\d[\d_]*(?:\.\d[\d_]*)?(?:[eE][+-]?\d[\d_]*)?)[fFdDmMuUlLnN]*")]
    private static partial Regex NumberPattern();

    internal static bool Supports(string language) => Languages.ContainsKey(language.Trim());

    internal static IEnumerable<CodeToken> Tokenize(string source, string language)
    {
        if (!Languages.TryGetValue(language.Trim(), out var profile)) yield break;
        for (int i = 0; i < source.Length;)
        {
            int start = i;
            char c = source[i];
            if (Matches(source, i, profile.BlockStart))
            {
                int end = source.IndexOf(profile.BlockEnd!, i + profile.BlockStart!.Length, StringComparison.Ordinal);
                i = end < 0 ? source.Length : end + profile.BlockEnd!.Length;
                yield return new CodeToken(start, i - start, CodeTokenKind.Comment);
                continue;
            }
            if (Matches(source, i, profile.LineComment))
            {
                int end = source.IndexOf('\n', i);
                i = end < 0 ? source.Length : end;
                yield return new CodeToken(start, i - start, CodeTokenKind.Comment);
                continue;
            }

            bool verbatim = profile.VerbatimStrings && c == '@' && i + 1 < source.Length && source[i + 1] == '"';
            if (verbatim || c is '"' or '\'' || (profile.BacktickStrings && c == (char)96))
            {
                if (verbatim) i++;
                i = ReadString(source, i, profile, verbatim);
                yield return new CodeToken(start, i - start, CodeTokenKind.String);
                continue;
            }
            if (profile.Variables && c == '$' && i + 1 < source.Length && (IsIdentifierStart(source[i + 1]) || source[i + 1] == '{'))
            {
                i++;
                if (source[i] == '{')
                {
                    int end = source.IndexOf('}', i + 1);
                    i = end < 0 ? i + 1 : end + 1;
                }
                else
                {
                    while (i < source.Length && (IsIdentifierPart(source[i]) || source[i] == ':')) i++;
                }
                yield return new CodeToken(start, i - start, CodeTokenKind.Variable);
                continue;
            }
            if (char.IsAsciiDigit(c))
            {
                var number = NumberPattern().Match(source, i);
                if (number.Success)
                {
                    i += number.Length;
                    yield return new CodeToken(start, number.Length, CodeTokenKind.Number);
                    continue;
                }
            }
            if (IsIdentifierStart(c) || (profile.VerbatimStrings && c == '@' && i + 1 < source.Length && IsIdentifierStart(source[i + 1])))
            {
                i++;
                while (i < source.Length && IsIdentifierPart(source[i])) i++;
                if (profile.Keywords.Contains(source[start..i]))
                    yield return new CodeToken(start, i - start, CodeTokenKind.Keyword);
                continue;
            }
            i++;
        }
    }

    private static int ReadString(string source, int start, Profile profile, bool verbatim)
    {
        char quote = source[start];
        int delimiter = profile.TripleQuotes && start + 2 < source.Length && source[start + 1] == quote && source[start + 2] == quote ? 3 : 1;
        int i = start + delimiter;
        while (i < source.Length)
        {
            if (!verbatim && source[i] == profile.Escape && i + 1 < source.Length)
            {
                i += 2;
                continue;
            }
            if (source[i] == quote)
            {
                if (delimiter == 3)
                {
                    if (i + 2 < source.Length && source[i + 1] == quote && source[i + 2] == quote) return i + 3;
                }
                else if ((verbatim || profile.DoubleQuoteEscape) && i + 1 < source.Length && source[i + 1] == quote)
                {
                    i += 2;
                    continue;
                }
                else return i + 1;
            }
            if (source[i] == '\n' && delimiter == 1 && !verbatim && quote != (char)96 && !profile.MultilineStrings)
                return i;
            i++;
        }
        return i;
    }

    private static bool Matches(string source, int index, string? marker) =>
        marker is not null && source.AsSpan(index).StartsWith(marker, StringComparison.Ordinal);
    private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c is '_' or '$';
    private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    private static Dictionary<string, Profile> CreateProfiles()
    {
        var languages = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase);
        Add(["csharp", "cs", "c#"], "abstract as async await base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach get goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly record ref return sbyte sealed set short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using value var virtual void volatile where while yield required init with", "//", "/*", "*/", triple: true, verbatim: true);
        Add(["java"], "abstract assert boolean break byte case catch char class const continue default do double else enum extends false final finally float for if implements import instanceof int interface long native new null package private protected public record return sealed short static super switch synchronized this throw throws transient true try var void volatile while yield", "//", "/*", "*/", triple: true);
        Add(["c", "cpp", "c++", "h", "hpp"], "alignas alignof auto bool break case char class const constexpr continue default delete do double else enum extern false float for friend goto if inline int long namespace new nullptr operator private protected public register return short signed sizeof static struct switch template this throw true try typedef typename union unsigned using virtual void volatile while", "//", "/*", "*/");
        Add(["javascript", "js", "jsx", "typescript", "ts", "tsx"], "abstract any as async await boolean break case catch class const constructor continue debugger declare default delete do else enum export extends false finally for from function get if implements import in instanceof interface let module new null number object of package private protected public readonly return set static string super switch symbol this throw true try type typeof undefined unknown var void while with yield", "//", "/*", "*/", backticks: true);
        Add(["python", "py", "python3"], "and as assert async await break class continue def del elif else except False finally for from global if import in is lambda match case nonlocal None not or pass raise return True try while with yield", "#", triple: true);
        Add(["json"], "true false null");
        Add(["bash", "sh", "shell", "zsh"], "case do done elif else esac export fi for function if in local readonly return select then time until while", "#", backticks: true, variables: true, multiline: true);
        Add(["powershell", "ps1", "pwsh"], "begin break catch class continue data default do dynamicparam else elseif end enum exit filter finally for foreach from function if in param process return switch throw trap try until using var while workflow true false null", "#", "<#", "#>", doubleQuoteEscape: true, escape: (char)96, variables: true, insensitive: true, multiline: true);
        Add(["sql"], "add all alter and as asc begin between by case check column commit create cross database default delete desc distinct drop else end exists false foreign from full group having in index inner insert into is join key left like limit not null on or order outer primary references right rollback select set table then true union unique update values view when where with", "--", "/*", "*/", doubleQuoteEscape: true, insensitive: true, multiline: true);
        return languages;

        void Add(string[] aliases, string keywords, string? line = null, string? blockStart = null, string? blockEnd = null,
            bool triple = false, bool backticks = false, bool verbatim = false, bool doubleQuoteEscape = false,
            char escape = '\\', bool variables = false, bool insensitive = false, bool multiline = false)
        {
            var set = new HashSet<string>(keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                insensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var profile = new Profile(set, line, blockStart, blockEnd, triple, backticks, verbatim,
                doubleQuoteEscape, escape, variables, multiline);
            foreach (string alias in aliases) languages.Add(alias, profile);
        }
    }

    private sealed record Profile(HashSet<string> Keywords, string? LineComment, string? BlockStart, string? BlockEnd,
        bool TripleQuotes, bool BacktickStrings, bool VerbatimStrings, bool DoubleQuoteEscape, char Escape,
        bool Variables, bool MultilineStrings);
}
