# Chatbot

Chatbot is a Windows Forms desktop application for multi-turn conversations with local language models through Ollama and cloud models from OpenAI, Anthropic, and Google Gemini.

> **Preview:** Local inference with Qwen3 4B Instruct has been verified end to end. Cloud integrations have been tested with simulated HTTP responses, including provider switching, context handling, and API errors. Live cloud requests require a valid API key.

## Features

- Local Ollama connection with model selection and connection status.
- OpenAI, Anthropic, and Gemini connections with editable model IDs and masked API key fields.
- Independent conversations with provider-specific models, session-only history, and drafts.
- Context-aware replies, including stateless Gemini conversation steps.
- Asynchronous message requests, response cancellation, and provider-specific error feedback.
- Basic Markdown rendering for assistant replies, including headings, emphasis, lists, and code.
- Responsive conversation layout with selectable assistant text and themed native window controls.

## Supported providers

| Provider | Default model | API key |
| --- | --- | --- |
| [Ollama](https://ollama.com/) | `qwen3:4b-instruct` | Not required |
| [OpenAI](https://platform.openai.com/api-keys) | `gpt-6-luna` | Required |
| [Anthropic](https://platform.claude.com/) | `claude-haiku-5-5` | Required |
| [Google Gemini](https://aistudio.google.com/apikeys) | `gemini-3.5-flash-lite` | Required |

## Download

Download the Windows x64 ZIP from the [releases page](https://github.com/Ohualtex/Chatbot/releases), extract the entire archive, and run `Chatbot.exe`.

The package requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Ollama and model weights are not bundled. Ollama is required only for local inference.

## Local model setup

1. Install [Ollama for Windows](https://ollama.com/download/windows) and start it.
2. Download the default [Qwen3 4B Instruct model](https://ollama.com/library/qwen3:4b-instruct) (approximately 2.5 GB).

   ```powershell
   ollama pull qwen3:4b-instruct
   ```

3. Open Chatbot and select an installed model. If Ollama is not detected, open **Settings** and refresh the connection.

Chatbot connects to Ollama at `http://127.0.0.1:11434`. The initial model download requires internet access. Local chat requests go to the Ollama service on the same device.

## Cloud provider setup

1. Obtain an API key from your chosen provider.
2. Open **Settings**, select **OpenAI • Cloud**, **Anthropic • Cloud**, or **Gemini • Cloud**, and enter the API key and model ID.
3. Select **Apply** to open a new conversation with that provider and send a message.

Cloud requests require an internet connection and may incur API usage charges. Model availability and usage limits depend on the provider and the API account.

## Run from source

Install the .NET 10 SDK (or a compatible newer SDK) on Windows, then run the following from the repository directory:

```powershell
dotnet run --project Chatbot.csproj --configuration Release
```

## Project structure

- `Models/` — conversations, provider settings, turns, and message context.
- `Services/` — asynchronous HTTP clients for Ollama, OpenAI, Anthropic, and Gemini.
- `UI/` — windows, settings, message presentation, Markdown rendering, and shared visual components.
- `Assets/` — application icon.

## Data and current limitations

Conversation history, drafts, and API keys remain in application memory and are cleared when the application closes. Each cloud provider has its own session-only API key. Changing the active provider starts a fresh conversation, and existing conversations retain their provider and model.

Messages and conversation context in cloud conversations are sent to the selected provider. Cloud services may process or retain data according to their terms. Persistent history is not implemented. Model files are managed by Ollama separately.

## Screenshots

The chat screenshot shows a live Qwen3 4B Instruct response. The cloud settings screenshot uses a masked test key.

![Chatbot with a formatted Qwen3 4B Instruct reply](docs/screenshots/chat.png)

![Gemini cloud connection settings](docs/screenshots/cloud-settings.png)
