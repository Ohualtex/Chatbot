using System.Text.Json;
using System.Text.Json.Nodes;

namespace Chatbot.Services;

// Interactions streaming does not return the final steps array. Rebuild it for stateless replay.
internal sealed class GeminiStreamSteps(Action<string>? onFragment)
{
    private readonly SortedDictionary<int, Step> steps = [];
    private bool hasVisibleText;

    internal void Start(int index, JsonElement value)
    {
        if (index < 0 || value.ValueKind != JsonValueKind.Object ||
            JsonNode.Parse(value.GetRawText()) is not JsonObject node ||
            Text(node["type"]) is not ("model_output" or "thought"))
            throw new ChatServiceException("Gemini returned an unsupported conversation step.");

        var step = new Step(node);
        if (!steps.TryAdd(index, step))
            throw new ChatServiceException("Gemini returned a duplicate conversation step.");

        if (step.Kind == "model_output" && node["content"] is JsonArray content)
            foreach (var part in content.OfType<JsonObject>())
                if (Text(part["type"]) == "text" && Text(part["text"]) is { Length: > 0 } text)
                    Show(text, newPart: true);
    }

    internal void Delta(int index, JsonElement value)
    {
        var step = OpenStep(index);
        if (value.ValueKind != JsonValueKind.Object || JsonNode.Parse(value.GetRawText()) is not JsonObject delta)
            throw new ChatServiceException("Gemini returned an invalid conversation delta.");

        string? kind = Text(delta["type"]);
        if (step.Kind == "model_output" && kind == "text")
        {
            string text = Text(delta["text"]) ?? throw new ChatServiceException("Gemini returned an invalid text delta.");
            if (text.Length == 0) return;
            var content = Array(step.Json, "content");
            if (content.LastOrDefault() is JsonObject last && Text(last["type"]) == "text")
            {
                string previous = Text(last["text"]) ?? "";
                last["text"] = previous + text;
                Show(text, newPart: previous.Length == 0);
            }
            else
            {
                content.Add(new JsonObject { ["type"] = "text", ["text"] = text });
                Show(text, newPart: true);
            }
        }
        else if (step.Kind == "model_output" && kind is "image" or "audio")
        {
            // These content parts are opaque to the text UI but belong to the original replay history.
            Array(step.Json, "content").Add(delta.DeepClone());
        }
        else if (step.Kind == "thought" && kind == "thought_signature" && Text(delta["signature"]) is not null)
        {
            step.Json["signature"] = delta["signature"]!.DeepClone();
        }
        else if (step.Kind == "thought" && kind == "thought_summary" && delta["content"] is JsonObject summary)
        {
            Array(step.Json, "summary").Add(summary.DeepClone());
        }
        else
        {
            // Do not silently commit a step that cannot be faithfully reconstructed.
            throw new ChatServiceException("Gemini returned an unsupported conversation delta.");
        }
    }

    internal void Stop(int index) => OpenStep(index).Closed = true;

    internal JsonElement[] Complete()
    {
        if (steps.Count == 0 || steps.Values.Any(step => !step.Closed))
            throw new ChatServiceException("Gemini did not complete its conversation steps.");
        return steps.Values.Select(step => JsonSerializer.SerializeToElement(step.Json)).ToArray();
    }

    private Step OpenStep(int index)
    {
        if (!steps.TryGetValue(index, out var step) || step.Closed)
            throw new ChatServiceException("Gemini returned an out-of-order conversation step.");
        return step;
    }

    private void Show(string text, bool newPart)
    {
        if (newPart && hasVisibleText) onFragment?.Invoke("\n\n");
        hasVisibleText = true;
        onFragment?.Invoke(text);
    }

    private static JsonArray Array(JsonObject node, string name)
    {
        if (node[name] is null) node[name] = new JsonArray();
        return node[name] as JsonArray ?? throw new ChatServiceException("Gemini returned an invalid content array.");
    }

    private static string? Text(JsonNode? value) =>
        value is JsonValue scalar && scalar.TryGetValue<string>(out var text) ? text : null;

    private sealed class Step(JsonObject json)
    {
        internal JsonObject Json { get; } = json;
        internal string Kind => Text(Json["type"])!;
        internal bool Closed { get; set; }
    }
}
