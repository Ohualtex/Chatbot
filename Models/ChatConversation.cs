using System.Text.Json;

namespace Chatbot.Models;

internal sealed record ChatMessage(string Role, string Content);

internal sealed class ChatTurn(string prompt)
{
    internal string Prompt { get; } = prompt;
    internal string? Reply { get; set; }
    internal string? Error { get; set; }
    internal bool ReplyTruncated { get; set; }
    internal bool ReplyInterrupted { get; set; }
    internal bool HasCompleteReply => Reply is not null && !ReplyInterrupted;
}

internal enum ChatProvider { Ollama, OpenAi, Anthropic, Gemini }

internal static class ChatProviderNames
{
    internal static string DisplayName(this ChatProvider provider) => provider switch
    {
        ChatProvider.OpenAi => "OpenAI",
        ChatProvider.Anthropic => "Anthropic",
        ChatProvider.Gemini => "Gemini",
        _ => "Ollama"
    };
}

internal sealed class CloudSettings(string model, string? apiKey = null)
{
    internal string Model { get; } = model;
    internal string? ApiKey { get; } = apiKey;
}

internal sealed class ChatConversation(ChatProvider provider, string model)
{
    internal ChatProvider Provider { get; } = provider;
    internal string Model { get; set; } = model;
    internal List<ChatTurn> Turns { get; } = [];
    internal List<JsonElement> GeminiHistory { get; } = [];
    internal string Draft { get; set; } = "";
    internal string SystemInstruction { get; set; } = "";
    internal OllamaOptions LocalOptions { get; set; } = OllamaOptions.Default;
    internal CloudGenerationOptions CloudOptions { get; set; } = CloudGenerationOptions.Default;
    internal string? CustomTitle { get; set; }
    internal string Title
    {
        get
        {
            if (CustomTitle is not null) return CustomTitle;
            if (Turns.Count == 0) return "New chat";
            string text = Turns[0].Prompt.ReplaceLineEndings(" ").Trim();
            var elements = new System.Globalization.StringInfo(text);
            return elements.LengthInTextElements <= 36 ? text : elements.SubstringByTextElements(0, 35) + "…";
        }
    }

    internal bool Matches(string query) =>
        query.Length == 0 ||
        Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
        Turns.Any(turn => turn.Prompt.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                          turn.Reply?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true);

    // Gemini replays structured provider steps rather than plain assistant text.
    // Each successfully completed turn contributes one user_input followed by its model steps.
    internal List<JsonElement> GeminiContextBefore(ChatTurn current)
    {
        int index = Turns.IndexOf(current);
        if (index < 0) throw new ArgumentException("Turn does not belong to this conversation.", nameof(current));
        int preceding = Turns.Take(index).Count(turn => turn.HasCompleteReply);
        var starts = GeminiHistory.Select((step, position) => (step, position))
            .Where(item => item.step.TryGetProperty("type", out var type) &&
                type.ValueKind == JsonValueKind.String && type.ValueEquals("user_input"))
            .Select(item => item.position).ToArray();
        if (starts.Length != Turns.Count(turn => turn.HasCompleteReply) ||
            (GeminiHistory.Count > 0 && (starts.Length == 0 || starts[0] != 0)))
            throw new InvalidOperationException("Gemini history is incomplete.");
        int end = preceding < starts.Length ? starts[preceding] : GeminiHistory.Count;
        return GeminiHistory.Take(end).ToList();
    }

    internal List<ChatMessage> ContextFor(ChatTurn current, string? editedPrompt = null)
    {
        // A failed or cancelled turn must not become part of the model's context.
        var messages = new List<ChatMessage>();
        foreach (var turn in Turns)
        {
            if (ReferenceEquals(turn, current)) break;
            if (!turn.HasCompleteReply || turn.Reply is not { } reply) continue;
            messages.Add(new ChatMessage("user", turn.Prompt));
            messages.Add(new ChatMessage("assistant", reply));
        }
        messages.Add(new ChatMessage("user", editedPrompt ?? current.Prompt));
        return messages;
    }
}
