using System.Runtime.CompilerServices;
using System.Text;

namespace Chatbot.Services;

internal sealed record ServerSentEvent(string? Name, string Data);

// SSE event boundaries are blank lines, not individual HTTP reads.
internal static class ServerSentEvents
{
    internal static async IAsyncEnumerable<ServerSentEvent> ReadAsync(Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        var data = new StringBuilder();
        string? name = null;
        bool hasData = false;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (line.Length == 0)
            {
                if (hasData) yield return new ServerSentEvent(name, data.ToString());
                data.Clear();
                name = null;
                hasData = false;
                continue;
            }

            if (line[0] == ':') continue;
            int colon = line.IndexOf(':');
            string field = colon < 0 ? line : line[..colon];
            string value = colon < 0 ? "" : line[(colon + 1)..];
            if (value.StartsWith(' ')) value = value[1..];
            if (field == "event") name = value;
            else if (field == "data")
            {
                if (hasData) data.Append('\n');
                data.Append(value);
                hasData = true;
            }
        }
        // An event without its terminating blank line is an incomplete frame.
    }
}
