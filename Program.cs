using Chatbot.Services;
using Chatbot.UI;

namespace Chatbot;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:11434/"), Timeout = TimeSpan.FromMinutes(3) };
        using var cloudClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(3) };
        using Stream iconStream = typeof(Program).Assembly.GetManifestResourceStream("Chatbot.AppIcon")!;
        using var icon = new Icon(iconStream);
        string dataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Chatbot");
        using var history = new HistoryStore(Path.Combine(dataPath, "conversations.json"));
        var placement = new WindowPlacementStore(Path.Combine(dataPath, "window-placement.json"));
        using var form = new ChatForm(new ChatService(client), new OpenAiService(cloudClient), new AnthropicService(cloudClient), new GeminiService(cloudClient), history, placement) { Icon = icon };
        Application.Run(form);
    }
}
