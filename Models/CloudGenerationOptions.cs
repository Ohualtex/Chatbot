using System.Globalization;

namespace Chatbot.Models;

// Only expose reasoning levels verified for the built-in model IDs, not arbitrary custom models.
internal sealed record CloudGenerationOptions(int? MaxOutputTokens = null, string? ReasoningEffort = null)
{
    internal static CloudGenerationOptions Default { get; } = new();

    internal static string[] SupportedEfforts(ChatProvider provider, string model) => (provider, model) switch
    {
        (ChatProvider.OpenAi, "gpt-6-luna") => ["none", "low", "medium", "high", "xhigh", "max"],
        (ChatProvider.Anthropic, "claude-haiku-5-5") => ["low", "medium", "high", "xhigh", "max"],
        (ChatProvider.Gemini, "gemini-3.5-flash-lite") => ["minimal", "low", "medium", "high"],
        _ => []
    };

    internal CloudGenerationOptions For(ChatProvider provider, string model) =>
        new(MaxOutputTokens is >= 16 and <= 16384 ? MaxOutputTokens : null,
            ReasoningEffort is not null && SupportedEfforts(provider, model).Contains(ReasoningEffort) ? ReasoningEffort : null);

    internal static bool TryParse(string output, string? effort, ChatProvider provider, string model,
        out CloudGenerationOptions options)
    {
        options = Default;
        int? max = null;
        if (!string.IsNullOrWhiteSpace(output))
        {
            if (!int.TryParse(output.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                value is < 16 or > 16384) return false;
            max = value;
        }
        if (effort is not null && !SupportedEfforts(provider, model).Contains(effort)) return false;
        options = new CloudGenerationOptions(max, effort);
        return true;
    }
}
