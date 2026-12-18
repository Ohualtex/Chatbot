using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

// Window geometry is local UI state, independent of the conversation history.
internal sealed class WindowPlacementStore(string path)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true
    };

    internal WindowPlacement? Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            var placement = JsonSerializer.Deserialize<WindowPlacement>(file, Json);
            return placement?.IsValid == true ? placement : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    internal bool Save(WindowPlacement placement)
    {
        if (!placement.IsValid) return false;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, placement, Json);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // A failed preference write must not prevent the user from closing the app.
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
