using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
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
        IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken, Action<string>? onFragment = null, CloudGenerationOptions? options = null, string? systemInstruction = null)
    {
        var parameters = (options ?? CloudGenerationOptions.Default).For(ChatProvider.Anthropic, model);
        var payload = new Dictionary<string, object>
        {
            ["model"] = model, ["messages"] = messages, ["max_tokens"] = parameters.MaxOutputTokens ?? MaxOutputTokens, ["stream"] = true
        };
        if (!string.IsNullOrWhiteSpace(systemInstruction)) payload["system"] = systemInstruction;
        if (parameters.ReasoningEffort is { } effort) payload["output_config"] = new { effort };
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(payload, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Add("anthropic-version", "2026-10-21");

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var token = deadline.Token;
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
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

        var blocks = new SortedDictionary<int, StringBuilder>();
        var openTextBlocks = new HashSet<int>();
        bool started = false;
        bool hasVisibleText = false;
        string? stopReason = null;
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            await foreach (var frame in ServerSentEvents.ReadAsync(stream, token))
            {
                token.ThrowIfCancellationRequested();
                var item = JsonSerializer.Deserialize<StreamEvent>(frame.Data, Json)
                    ?? throw new ChatServiceException("Anthropic returned an unreadable stream event.");
                switch (item.Type)
                {
                    case "message_start":
                        if (started || item.Message?.Role != "assistant")
                            throw new ChatServiceException("Anthropic returned an invalid reply.");
                        started = true;
                        stopReason = item.Message.StopReason;
                        break;
                    case "content_block_start":
                        if (started && item.Index is int index && item.ContentBlock is { Type: "text" } block)
                        {
                            if (!blocks.TryAdd(index, new StringBuilder()))
                                throw new ChatServiceException("Anthropic returned a duplicate content block.");
                            openTextBlocks.Add(index);
                            AppendText(index, block.Text);
                        }
                        break;
                    case "content_block_delta":
                        if (started && item.Index is int deltaIndex && item.Delta is { Type: "text_delta" } delta)
                        {
                            if (!openTextBlocks.Contains(deltaIndex))
                                throw new ChatServiceException("Anthropic returned an invalid content delta.");
                            AppendText(deltaIndex, delta.Text);
                        }
                        break;
                    case "content_block_stop":
                        if (item.Index is int stopIndex) openTextBlocks.Remove(stopIndex);
                        break;
                    case "message_delta":
                        if (item.Delta?.StopReason is { } reason) stopReason = reason;
                        break;
                    case "message_stop":
                        if (!started || stopReason is null || openTextBlocks.Count != 0)
                            throw new ChatServiceException("Anthropic did not complete this reply. Try again.");

                        string reply = string.Join("\n\n", blocks.Values.Select(text => text.ToString())
                            .Where(text => !string.IsNullOrWhiteSpace(text)));
                        if (reply.Length == 0)
                        {
                            string error = stopReason switch
                            {
                                "max_tokens" => "Anthropic reached the output limit before producing text. Try a shorter request.",
                                "refusal" => "Claude declined this request.",
                                _ => "Anthropic returned an empty reply."
                            };
                            throw new ChatServiceException(error);
                        }
                        return (reply, stopReason == "max_tokens");
                    case "error":
                        throw new ChatServiceException("Anthropic could not finish the reply. Try again.");
                }
            }
        }
        catch (JsonException) { throw new ChatServiceException("Anthropic returned an unreadable response."); }
        catch (IOException)
        {
            token.ThrowIfCancellationRequested();
            throw new ChatServiceException("The Anthropic response stream was interrupted.");
        }

        token.ThrowIfCancellationRequested();
        throw new ChatServiceException("Anthropic did not complete this reply. Try again.");

        void AppendText(int index, string? text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var block = blocks[index];
            if (block.Length == 0 && hasVisibleText) onFragment?.Invoke("\n\n");
            block.Append(text);
            hasVisibleText = true;
            onFragment?.Invoke(text);
        }
    }

    private sealed record StreamEvent(string? Type, int? Index, MessageStart? Message,
        [property: JsonPropertyName("content_block")] TextBlock? ContentBlock, DeltaBlock? Delta);
    private sealed record MessageStart(string? Role, [property: JsonPropertyName("stop_reason")] string? StopReason);
    private sealed record TextBlock(string? Type, string? Text);
    private sealed record DeltaBlock(string? Type, string? Text,
        [property: JsonPropertyName("stop_reason")] string? StopReason);
}
