using System.Text.Json;

namespace Chatbot.Models;

internal sealed record ChatMessage(string Role, string Content);

internal sealed class ChatTurn(string prompt)
{
    internal string Prompt { get; } = prompt;
    internal string? Reply { get; set; }
    internal string? Error { get; set; }
    internal bool ReplyTruncated { get; set; }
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

    internal List<ChatMessage> ContextFor(ChatTurn current)
    {
        // A failed or cancelled turn must not become part of the model's context.
        var messages = new List<ChatMessage>();
        foreach (var turn in Turns)
        {
            if (ReferenceEquals(turn, current)) break;
            if (turn.Reply is not { } reply) continue;
            messages.Add(new ChatMessage("user", turn.Prompt));
            messages.Add(new ChatMessage("assistant", reply));
        }
        messages.Add(new ChatMessage("user", current.Prompt));
        return messages;
    }
}
