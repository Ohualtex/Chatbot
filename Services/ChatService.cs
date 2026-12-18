using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using System.Text.Json.Serialization;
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

    internal async Task<(string Text, bool Truncated)> SendAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken, Action<string>? onFragment = null, OllamaOptions? options = null, string? systemInstruction = null)
    {
        if (string.IsNullOrWhiteSpace(model) || messages.Count == 0)
            throw new ChatServiceException("Choose a model and enter a message.");

        if (!string.IsNullOrWhiteSpace(systemInstruction))
            messages = [new ChatMessage("system", systemInstruction), ..messages];

        var parameters = (options?.IsValid == true ? options : OllamaOptions.Default).ToRequestOptions();
        // ResponseHeadersRead avoids buffering the response and requires a deadline for the body, too.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var token = deadline.Token;
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = JsonContent.Create(new { model, messages, stream = true, options = parameters }, options: Json)
        };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new ChatServiceException("The selected model is not available. Download it with Ollama first.");
        if (!response.IsSuccessStatusCode)
            throw new ChatServiceException("Ollama could not generate a reply. Try again.");

        var reply = new StringBuilder();
        bool finished = false;
        bool truncated = false;
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(token) is { } line)
            {
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(line)) continue;
                var chunk = JsonSerializer.Deserialize<ChatResponse>(line, Json)
                    ?? throw new ChatServiceException("Ollama returned an empty response chunk.");
                if (!string.IsNullOrWhiteSpace(chunk.Error))
                    throw new ChatServiceException("Ollama could not finish the reply. Try again.");
                if (chunk.Message is { Role: "assistant", Content: { Length: > 0 } fragment })
                {
                    reply.Append(fragment);
                    onFragment?.Invoke(fragment);
                }
                if (chunk.Done)
                {
                    finished = true;
                    truncated = chunk.DoneReason == "length";
                    break;
                }
            }
        }
        catch (JsonException) { throw new ChatServiceException("Ollama returned an unreadable response."); }
        catch (IOException)
        {
            token.ThrowIfCancellationRequested();
            throw new ChatServiceException("The Ollama response stream was interrupted.");
        }

        token.ThrowIfCancellationRequested();
        if (!finished || string.IsNullOrWhiteSpace(reply.ToString()))
            throw new ChatServiceException("Ollama did not complete a valid reply. Try again.");
        return (reply.ToString(), truncated);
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
    private sealed record ChatResponse(ChatMessage? Message, bool Done, string? Error,
        [property: JsonPropertyName("done_reason")] string? DoneReason);
}

internal sealed class ChatServiceException(string message) : Exception(message);
