using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

internal sealed class AnthropicService(HttpClient client)
{
    internal const string DefaultModel = "claude-haiku-5-5";
    private const int MaxOutputTokens = 4096;
    private static readonly Uri Endpoint = new("https://api.anthropic.com/v1/messages");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task<(string Text, bool Truncated)> SendAsync(string apiKey, string model,
        IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { model, messages, max_tokens = MaxOutputTokens }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Add("anthropic-version", "2026-10-21");

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new ChatServiceException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Anthropic rejected the API key. Check it in Settings.",
            HttpStatusCode.Forbidden => "This Anthropic key does not have access. Check its workspace permissions.",
            HttpStatusCode.NotFound => "Anthropic could not find this model. Check the model ID and workspace access.",
            HttpStatusCode.TooManyRequests => "Anthropic reached a rate or usage limit. Check API usage or try again later.",
            HttpStatusCode.BadRequest => "Anthropic rejected the request. Check the model ID, billing, or conversation length.",
            HttpStatusCode.ServiceUnavailable or (HttpStatusCode)529 => "Anthropic is temporarily busy. Try again in a moment.",
            _ => "Anthropic could not generate a reply. Try again."
        });

        MessageResult? result;
        try
        {
            result = await response.Content.ReadFromJsonAsync<MessageResult>(Json, cancellationToken);
        }
        catch (JsonException)
        {
            throw new ChatServiceException("Anthropic returned an unreadable response.");
        }

        if (result is not { Role: "assistant" })
            throw new ChatServiceException("Anthropic returned an invalid reply.");

        string reply = string.Join("\n\n", (result.Content ?? [])
            .Where(block => block is { Type: "text" } && !string.IsNullOrWhiteSpace(block.Text))
            .Select(block => block!.Text));
        bool truncated = result.StopReason == "max_tokens";
        if (reply.Length == 0)
        {
            string error = result.StopReason switch
            {
                "max_tokens" => "Anthropic reached the output limit before producing text. Try a shorter request.",
                "refusal" => "Claude declined this request.",
                _ => "Anthropic returned an empty reply."
            };
            throw new ChatServiceException(error);
        }

        return (reply, truncated);
    }

    private sealed record MessageResult(string? Role, TextBlock?[]? Content,
        [property: JsonPropertyName("stop_reason")] string? StopReason);
    private sealed record TextBlock(string? Type, string? Text);
}
