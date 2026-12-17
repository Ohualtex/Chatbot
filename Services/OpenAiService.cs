using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

internal sealed class OpenAiService(HttpClient client)
{
    internal const string DefaultModel = "gpt-6-luna";
    private static readonly Uri Endpoint = new("https://api.openai.com/v1/responses");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task<string> SendAsync(string apiKey, string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            // Conversation context is supplied with each request.
            Content = JsonContent.Create(new { model, input = messages, store = false }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new ChatServiceException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "OpenAI rejected the API key. Check it in Settings.",
            HttpStatusCode.Forbidden => "This API key does not have access. Check its project permissions.",
            HttpStatusCode.NotFound => "OpenAI could not find this model. Check the model ID and project access.",
            HttpStatusCode.TooManyRequests => "OpenAI reached a rate or quota limit. Check API usage and billing, or try again later.",
            HttpStatusCode.BadRequest => "OpenAI rejected this request. Check the model ID or try a shorter conversation.",
            _ => "OpenAI could not generate a reply. Try again."
        });

        ResponsesResult? result;
        try
        {
            result = await response.Content.ReadFromJsonAsync<ResponsesResult>(Json, cancellationToken);
        }
        catch (JsonException)
        {
            throw new ChatServiceException("OpenAI returned an unreadable response.");
        }

        if (result?.Status != "completed")
            throw new ChatServiceException("OpenAI did not complete this reply. Try again.");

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
        return reply.Length > 0 ? reply : throw new ChatServiceException("OpenAI returned an empty reply.");
    }

    private sealed record ResponsesResult(string? Status, OutputItem?[]? Output);
    private sealed record OutputItem(string? Type, string? Role, ContentPart?[]? Content);
    private sealed record ContentPart(string? Type, string? Text, string? Refusal);
}
