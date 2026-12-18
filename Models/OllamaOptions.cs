using System.Globalization;

namespace Chatbot.Models;

internal sealed record OllamaOptions(int ContextLength = 4096, decimal? Temperature = null, int? MaxOutputTokens = null)
{
    internal static OllamaOptions Default { get; } = new();
    internal bool IsValid => ContextLength is >= 1024 and <= 32768 &&
        (Temperature is null or >= 0 and <= 2) && (MaxOutputTokens is null or >= 1 and <= 16384);

    internal static bool TryParse(string context, string temperature, string output, out OllamaOptions options)
    {
        options = Default;
        if (!int.TryParse(context.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int contextLength)) return false;

        decimal? sampling = null;
        string value = temperature.Trim();
        if (value.Length > 0)
        {
            const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
            if (!decimal.TryParse(value, styles, CultureInfo.CurrentCulture, out decimal parsed) &&
                !decimal.TryParse(value, styles, CultureInfo.InvariantCulture, out parsed)) return false;
            sampling = parsed;
        }
        int? maxOutput = null;
        if (!string.IsNullOrWhiteSpace(output))
        {
            if (!int.TryParse(output.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)) return false;
            maxOutput = parsed;
        }

        var candidate = new OllamaOptions(contextLength, sampling, maxOutput);
        if (!candidate.IsValid) return false;
        options = candidate;
        return true;
    }

    internal Dictionary<string, object> ToRequestOptions()
    {
        var parameters = new Dictionary<string, object> { ["num_ctx"] = ContextLength };
        if (Temperature is { } temperature) parameters["temperature"] = temperature;
        if (MaxOutputTokens is { } maxOutput) parameters["num_predict"] = maxOutput;
        return parameters;
    }
}
