using System.Text.Json;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

// Owns the single-writer lock for the lifetime of the application.
internal sealed class HistoryStore : IDisposable
{
    private const int SchemaVersion = 1;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string path;
    private FileStream? writerLock;
    private bool writable;
    internal string? Warning { get; private set; }

    internal HistoryStore(string path)
    {
        this.path = Path.GetFullPath(path);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
            writerLock = new FileStream(this.path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            writable = true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Warning = "History is unavailable. Another instance may be using the file, or the folder may be read-only.";
        }
    }

    internal (List<ChatConversation> Conversations, int SelectedIndex) Load()
    {
        if (!writable) return ([], -1);
        try
        {
            using var file = File.OpenRead(path);
            var document = JsonSerializer.Deserialize<HistoryDocument>(file, Json);
            if (document is null || document.Version != SchemaVersion || document.Conversations is null)
                throw new JsonException("Unsupported or invalid history format.");

            var conversations = document.Conversations.Select(RestoreConversation).ToList();
            int selectedIndex = conversations.Count == 0 ? -1
                : Math.Clamp(document.SelectedIndex, 0, conversations.Count - 1);
            return (conversations, selectedIndex);
        }
        catch (FileNotFoundException) { return ([], -1); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            writable = false;
            Warning = "History could not be read. The original file is preserved; saving is disabled for this session.";
            return ([], -1);
        }
    }

    internal bool Save(IReadOnlyList<ChatConversation> conversations, int selectedIndex)
    {
        if (!writable) return false;

        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            // Explicit snapshots exclude credentials and all transient UI state.
            var document = new HistoryDocument(SchemaVersion, selectedIndex,
                conversations.Select(chat => new ConversationEntry(chat.Provider, chat.Model, chat.Draft,
                    chat.Turns.Select(turn => new TurnEntry(turn.Prompt, turn.Reply, turn.Error, turn.ReplyTruncated, turn.ReplyInterrupted)).ToArray(),
                    chat.GeminiHistory.ToArray(), chat.CustomTitle,
                    chat.Provider == ChatProvider.Ollama ? chat.LocalOptions : null,
                    chat.Provider != ChatProvider.Ollama ? chat.CloudOptions.For(chat.Provider, chat.Model) : null,
                    string.IsNullOrWhiteSpace(chat.SystemInstruction) ? null : chat.SystemInstruction)).ToArray());

            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, document, Json);
                file.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
            Warning = null;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            Warning = "History could not be saved. The previous file is preserved. The app will retry after the next change.";
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    private static ChatConversation RestoreConversation(ConversationEntry? entry)
    {
        if (entry is null || !Enum.IsDefined(entry.Provider) || string.IsNullOrWhiteSpace(entry.Model) ||
            entry.Draft is null || entry.Turns is null || entry.GeminiHistory is null ||
            entry.GeminiHistory.Any(step => step.ValueKind != JsonValueKind.Object) ||
            (entry.Provider != ChatProvider.Gemini && entry.GeminiHistory.Length > 0))
            throw new JsonException("Invalid conversation.");

        var conversation = new ChatConversation(entry.Provider, entry.Model) { Draft = entry.Draft, CustomTitle = string.IsNullOrWhiteSpace(entry.CustomTitle) ? null : entry.CustomTitle.Trim() };
        conversation.SystemInstruction = entry.SystemInstruction?.Trim() ?? "";
        if (entry.Provider == ChatProvider.Ollama && entry.LocalOptions is { IsValid: true } options)
            conversation.LocalOptions = options;
        if (entry.Provider != ChatProvider.Ollama && entry.CloudOptions is { } cloudOptions)
            conversation.CloudOptions = cloudOptions.For(entry.Provider, entry.Model);
        foreach (var turn in entry.Turns)
        {
            if (turn is null || string.IsNullOrWhiteSpace(turn.Prompt))
                throw new JsonException("Invalid turn.");

            conversation.Turns.Add(new ChatTurn(turn.Prompt)
            {
                Reply = turn.Reply,
                Error = turn.Reply is null ? turn.Error ?? "Response interrupted when the app closed." : null,
                ReplyTruncated = turn.Reply is not null && turn.ReplyTruncated,
                ReplyInterrupted = turn.Reply is not null && turn.ReplyInterrupted
            });
        }
        conversation.GeminiHistory.AddRange(entry.GeminiHistory);
        return conversation;
    }

    public void Dispose()
    {
        writable = false;
        writerLock?.Dispose();
        writerLock = null;
    }

    private sealed record HistoryDocument(int Version, int SelectedIndex, ConversationEntry?[]? Conversations);
    private sealed record ConversationEntry(ChatProvider Provider, string Model, string Draft, TurnEntry?[]? Turns, JsonElement[]? GeminiHistory, string? CustomTitle = null, OllamaOptions? LocalOptions = null, CloudGenerationOptions? CloudOptions = null, string? SystemInstruction = null);
    private sealed record TurnEntry(string Prompt, string? Reply, string? Error, bool ReplyTruncated, bool ReplyInterrupted = false);
}
