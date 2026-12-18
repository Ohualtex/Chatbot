using System.Text;
using Chatbot.Models;

namespace Chatbot.Services;

internal enum ConversationExportFormat { Markdown, Text }

internal static class ConversationExporter
{
    internal static string Render(ChatConversation conversation, ConversationExportFormat format)
    {
        bool markdown = format == ConversationExportFormat.Markdown;
        var output = new StringBuilder();
        string title = conversation.Title.ReplaceLineEndings(" ");
        output.Append(markdown ? "# " + EscapeHeading(title) : title).Append("\n\n");

        foreach (var turn in conversation.Turns)
        {
            AppendMessage("User", turn.Prompt);
            AppendMessage("Assistant", turn.Reply ?? "");
            if (turn.ReplyInterrupted) AppendStatus("Response stopped.");
            if (turn.ReplyTruncated) AppendStatus("Response reached the output limit.");
            if (turn.Reply is null) AppendStatus(turn.Error ?? "No response available.");
        }

        return output.ToString().ReplaceLineEndings(Environment.NewLine);

        void AppendMessage(string role, string text)
        {
            output.Append(markdown ? $"## {role}\n\n" : $"{role}:\n");
            string normalized = text.ReplaceLineEndings("\n");
            output.Append(normalized);
            if (markdown && OpenFence(normalized) is { } fence)
                output.Append('\n').Append(fence);
            output.Append("\n\n");
        }

        void AppendStatus(string text)
        {
            if (markdown)
                output.AppendJoin("\n", text.ReplaceLineEndings("\n").Split('\n').Select(line => "> " + line));
            else output.Append('[').Append(text).Append(']');
            output.Append("\n\n");
        }
    }

    internal static string SuggestedFileName(string title)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        string name = new string(title.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray());
        if (name.Length > 100)
            name = name[..(char.IsHighSurrogate(name[99]) ? 99 : 100)];
        name = name.Trim().TrimEnd('.', ' ');
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..") return "conversation";

        // Device names are reserved even when an extension is appended.
        string device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (device is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
            (device.Length == 4 && (device.StartsWith("COM") || device.StartsWith("LPT")) && device[3] is >= '1' and <= '9'))
            name = "_" + name;
        return name;
    }

    internal static bool Save(string path, ChatConversation conversation, ConversationExportFormat format)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true))
                    writer.Write(Render(conversation, format));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string EscapeHeading(string title)
    {
        var output = new StringBuilder();
        foreach (char c in title)
        {
            if ("\\`*_{}[]<>()#+-.!|".Contains(c)) output.Append('\\');
            output.Append(c);
        }
        return output.ToString();
    }

    // An incomplete fenced block must not swallow the role headings of following turns.
    private static string? OpenFence(string text)
    {
        string? fence = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimStart();
            if (line.Length == 0 || line[0] is not ((char)96 or '~')) continue;
            int length = 1;
            while (length < line.Length && line[length] == line[0]) length++;
            if (length < 3) continue;
            if (fence is null) fence = line[..length];
            else if (fence[0] == line[0] && length >= fence.Length && string.IsNullOrWhiteSpace(line[length..]))
                fence = null;
        }
        return fence;
    }
}
