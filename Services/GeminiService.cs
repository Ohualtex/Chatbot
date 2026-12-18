using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

internal sealed class GeminiService(HttpClient client)
{
    internal const string DefaultModel = "gemini-3.5-flash-lite";
    private static readonly Uri Endpoint = new("https://generativelanguage.googleapis.com/v1beta/interactions");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task<(string Text, JsonElement[] Steps, bool Truncated)> SendAsync(string apiKey, string model,
        IReadOnlyList<JsonElement> history, string prompt, CancellationToken cancellationToken, Action<string>? onFragment = null, CloudGenerationOptions? options = null, string? systemInstruction = null)
    {
        var userStep = JsonSerializer.SerializeToElement(new
        {
            type = "user_input",
            content = new[] { new { type = "text", text = prompt } }
        }, Json);

        var parameters = (options ?? CloudGenerationOptions.Default).For(ChatProvider.Gemini, model);
        var config = new Dictionary<string, object>();
        if (parameters.MaxOutputTokens is { } max) config["max_output_tokens"] = max;
        if (parameters.ReasoningEffort is { } effort) config["thinking_level"] = effort;
        var payload = new Dictionary<string, object>
        {
            ["model"] = model, ["store"] = false, ["stream"] = true, ["input"] = history.Append(userStep)
        };
        if (!string.IsNullOrWhiteSpace(systemInstruction)) payload["system_instruction"] = systemInstruction;
        if (config.Count > 0) payload["generation_config"] = config;
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            // Replay the original model steps, including metadata required for stateless follow-ups.
            Content = JsonContent.Create(payload, options: Json)
        };
        request.Headers.Add("x-goog-api-key", apiKey);
        request.Headers.Add("Api-Revision", "2026-05-20");

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var token = deadline.Token;
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
            throw new ChatServiceException(await ErrorMessageAsync(response, token));

        var assembler = new GeminiStreamSteps(onFragment);
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            await foreach (var frame in ServerSentEvents.ReadAsync(stream, token))
            {
                token.ThrowIfCancellationRequested();
                if (frame.Data == "[DONE]") break;
                var item = JsonSerializer.Deserialize<StreamEvent>(frame.Data, Json)
                    ?? throw new ChatServiceException("Gemini returned an unreadable stream event.");
                switch (item.EventType)
                {
                    case "step.start":
                        assembler.Start(item.Index ?? -1, item.Step);
                        break;
                    case "step.delta":
                        assembler.Delta(item.Index ?? -1, item.Delta);
                        break;
                    case "step.stop":
                        assembler.Stop(item.Index ?? -1);
                        break;
                    case "interaction.completed":
                        bool truncated = item.Interaction?.Status == "incomplete";
                        if (item.Interaction?.Status != "completed" && !truncated)
                            throw new ChatServiceException("Gemini did not complete this reply. Try again.");
                        var steps = assembler.Complete();
                        string text = string.Join("\n\n", steps.SelectMany(VisibleText));
                        if (string.IsNullOrWhiteSpace(text))
                            throw new ChatServiceException(truncated
                                ? "Gemini reached the output limit before producing text. Increase the limit or lower reasoning effort."
                                : "Gemini returned an empty reply.");
                        return (text, [userStep, .. steps], truncated);
                    case "error":
                    case "interaction.failed":
                    case "interaction.cancelled":
                        throw new ChatServiceException("Gemini could not finish the reply. Try again.");
                }
            }
        }
        catch (JsonException) { throw new ChatServiceException("Gemini returned an unreadable response."); }
        catch (IOException)
        {
            token.ThrowIfCancellationRequested();
            throw new ChatServiceException("The Gemini response stream was interrupted.");
        }

        token.ThrowIfCancellationRequested();
        throw new ChatServiceException("Gemini did not complete this reply. Try again.");
    }

    private static IEnumerable<string> VisibleText(JsonElement step)
    {
        if (!HasType(step, "model_output") || !step.TryGetProperty("content", out var parts) || parts.ValueKind != JsonValueKind.Array)
            yield break;

        foreach (var part in parts.EnumerateArray())
        {
            if (HasType(part, "text") && part.TryGetProperty("text", out var value)
                && value.ValueKind == JsonValueKind.String && value.GetString() is { } text && !string.IsNullOrWhiteSpace(text))
                yield return text;
        }
    }

    private static bool HasType(JsonElement element, string type) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty("type", out var value)
        && value.ValueKind == JsonValueKind.String && value.ValueEquals(type);

    private static async Task<string> ErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            try
            {
                var error = await response.Content.ReadFromJsonAsync<ErrorEnvelope>(Json, cancellationToken);
                if (error?.Error?.Details?.Any(detail => detail?.Reason is "API_KEY_INVALID" or "API_KEY_EXPIRED") == true)
                    return "Gemini rejected the API key. Check it in Settings.";
            }
            catch (JsonException)
            {
                // A generic message is safer than displaying the response body.
            }
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Gemini rejected the API key. Check it in Settings.",
            HttpStatusCode.Forbidden => "Gemini denied access. Check the API key and project permissions.",
            HttpStatusCode.NotFound => "Gemini could not find this model. Check the model ID and project access.",
            HttpStatusCode.TooManyRequests => "Gemini reached a rate or quota limit. Check API usage or try again later.",
            HttpStatusCode.BadRequest => "Gemini rejected the request. Check the model ID or try a shorter conversation.",
            HttpStatusCode.ServiceUnavailable => "Gemini is temporarily busy. Try again in a moment.",
            _ => "Gemini could not generate a reply. Try again."
        };
    }

    private sealed record StreamEvent([property: JsonPropertyName("event_type")] string? EventType,
        int? Index, JsonElement Step, JsonElement Delta, Interaction? Interaction);
    private sealed record Interaction(string? Status);
    private sealed record ErrorEnvelope(ApiError? Error);
    private sealed record ApiError(ErrorDetail?[]? Details);
    private sealed record ErrorDetail(string? Reason);
}
