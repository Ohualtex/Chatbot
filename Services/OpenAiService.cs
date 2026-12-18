using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

internal sealed class OpenAiService(HttpClient client)
{
    internal const string DefaultModel = "gpt-6-luna";
    private static readonly Uri Endpoint = new("https://api.openai.com/v1/responses");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task<(string Text, bool Truncated)> SendAsync(string apiKey, string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken, Action<string>? onFragment = null, CloudGenerationOptions? options = null, string? systemInstruction = null)
    {
        var parameters = (options ?? CloudGenerationOptions.Default).For(ChatProvider.OpenAi, model);
        if (!string.IsNullOrWhiteSpace(systemInstruction))
            messages = [new ChatMessage("developer", systemInstruction), ..messages];
        var payload = new Dictionary<string, object> { ["model"] = model, ["input"] = messages, ["store"] = false, ["stream"] = true };
        if (parameters.MaxOutputTokens is { } max) payload["max_output_tokens"] = max;
        if (parameters.ReasoningEffort is { } effort) payload["reasoning"] = new { effort };
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            // Conversation context is supplied with each request.
            Content = JsonContent.Create(payload, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var token = deadline.Token;
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode) throw new ChatServiceException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "OpenAI rejected the API key. Check it in Settings.",
            HttpStatusCode.Forbidden => "This API key does not have access. Check its project permissions.",
            HttpStatusCode.NotFound => "OpenAI could not find this model. Check the model ID and project access.",
            HttpStatusCode.TooManyRequests => "OpenAI reached a rate or quota limit. Check API usage and billing, or try again later.",
            HttpStatusCode.BadRequest => "OpenAI rejected this request. Check the model ID or try a shorter conversation.",
            _ => "OpenAI could not generate a reply. Try again."
        });

        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            (int? Output, int? Content)? previousPart = null;
            await foreach (var frame in ServerSentEvents.ReadAsync(stream, token))
            {
                token.ThrowIfCancellationRequested();
                if (frame.Data == "[DONE]") break;
                var item = JsonSerializer.Deserialize<StreamEvent>(frame.Data, Json)
                    ?? throw new ChatServiceException("OpenAI returned an unreadable stream event.");
                switch (item.Type)
                {
                    case "response.output_text.delta":
                    case "response.refusal.delta":
                        if (!string.IsNullOrEmpty(item.Delta))
                        {
                            var part = (item.OutputIndex, item.ContentIndex);
                            if (previousPart is { } previous && previous != part) onFragment?.Invoke("\n\n");
                            previousPart = part;
                            onFragment?.Invoke(item.Delta);
                        }
                        break;
                    case "response.completed":
                        // The final response, not an individual text-part event, is authoritative.
                        if (item.Response?.Status != "completed")
                            throw new ChatServiceException("OpenAI did not complete this reply. Try again.");
                        return (ExtractReply(item.Response), false);
                    case "response.incomplete":
                        if (item.Response is { Status: "incomplete", IncompleteDetails.Reason: "max_output_tokens" } limited)
                            return (ExtractReply(limited, truncated: true), true);
                        throw new ChatServiceException("OpenAI did not complete this reply. Try a shorter conversation.");
                    case "response.failed":
                    case "error":
                        throw new ChatServiceException("OpenAI could not finish the reply. Try again.");
                }
            }
        }
        catch (JsonException) { throw new ChatServiceException("OpenAI returned an unreadable response."); }
        catch (IOException)
        {
            token.ThrowIfCancellationRequested();
            throw new ChatServiceException("The OpenAI response stream was interrupted.");
        }

        token.ThrowIfCancellationRequested();
        throw new ChatServiceException("OpenAI did not complete this reply. Try again.");
    }

    private static string ExtractReply(ResponsesResult result, bool truncated = false)
    {
        var blocks = (result.Output ?? [])
            .Where(item => item?.Type == "message" && item.Role == "assistant")
            .SelectMany(item => item!.Content ?? [])
            .Select(part => part?.Type switch
            {
                "output_text" => part.Text,
                "refusal" => part.Refusal,
                _ => null
            })
            .Where(text => !string.IsNullOrWhiteSpace(text));

        string reply = string.Join("\n\n", blocks);
        return reply.Length > 0 ? reply : throw new ChatServiceException(truncated
            ? "OpenAI reached the output limit before producing text. Increase the limit or lower reasoning effort."
            : "OpenAI returned an empty reply.");
    }

    private sealed record StreamEvent(string? Type, string? Delta,
        [property: JsonPropertyName("output_index")] int? OutputIndex,
        [property: JsonPropertyName("content_index")] int? ContentIndex,
        ResponsesResult? Response);
    private sealed record ResponsesResult(string? Status, OutputItem?[]? Output,
        [property: JsonPropertyName("incomplete_details")] IncompleteDetails? IncompleteDetails);
    private sealed record IncompleteDetails(string? Reason);
    private sealed record OutputItem(string? Type, string? Role, ContentPart?[]? Content);
    private sealed record ContentPart(string? Type, string? Text, string? Refusal);
}
