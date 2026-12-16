using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

internal sealed class ChatService(HttpClient client)
{
    internal const string DefaultModel = "qwen3:4b-instruct";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task<IReadOnlyList<string>> GetModelsAsync(CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync("api/tags", cancellationToken);
        if (!response.IsSuccessStatusCode) throw new ChatServiceException("Ollama could not list its models.");
        var data = await ReadAsync<ModelList>(response, cancellationToken);
        return data.Models?.Where(model => model is not null && !string.IsNullOrWhiteSpace(model.Name))
            .Select(model => model.Name!).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [];
    }

    internal async Task<string> SendAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model) || messages.Count == 0)
            throw new ChatServiceException("Choose a model and enter a message.");

        var request = new { model, messages, stream = false, options = new { num_ctx = 4096 } };
        using var response = await client.PostAsJsonAsync("api/chat", request, Json, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new ChatServiceException("The selected model is not available. Download it with Ollama first.");
        if (!response.IsSuccessStatusCode)
            throw new ChatServiceException("Ollama could not generate a reply. Try again.");
        var data = await ReadAsync<ChatResponse>(response, cancellationToken);
        if (data.Message is not { Role: "assistant", Content: string content } || string.IsNullOrWhiteSpace(content))
            throw new ChatServiceException("The model returned an empty or invalid reply.");
        return content;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<T>(stream, Json, cancellationToken)
                ?? throw new ChatServiceException("Ollama returned an empty response.");
        }
        catch (JsonException)
        {
            throw new ChatServiceException("Ollama returned an unreadable response.");
        }
    }

    private sealed record ModelList(ModelInfo[]? Models);
    private sealed record ModelInfo(string? Name);
    private sealed record ChatResponse(ChatMessage? Message);
}

internal sealed class ChatServiceException(string message) : Exception(message);
