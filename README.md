# Chatbot

Chatbot is a Windows Forms desktop application for chatting with local language models through [Ollama](https://ollama.com/). It provides a lightweight, responsive interface for multi-turn conversations without requiring a cloud API key.

> **Preview:** Version 0.1.0 has been tested with Qwen3 4B Instruct running locally through Ollama. The model answered an initial prompt and recalled the test code in a follow-up message.

## Features

- Local Ollama connection with model selection and connection status.
- Multiple independent conversations with session-only history and drafts.
- Context-aware replies using the completed turns of each conversation.
- Asynchronous message requests, response cancellation, and connection error feedback.
- Basic Markdown rendering for assistant replies, including headings, emphasis, lists, and code.
- Responsive conversation layout with selectable assistant text and themed native window controls.

## Download

Download the Windows x64 ZIP from the [releases page](https://github.com/Ohualtex/Chatbot/releases), extract the entire archive, and run `Chatbot.exe`.

The preview package requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Ollama and model weights are not bundled.

## Local model setup

1. Install [Ollama for Windows](https://ollama.com/download/windows) and start it.
2. Download the default [Qwen3 4B Instruct model](https://ollama.com/library/qwen3:4b-instruct) (approximately 2.5 GB).

   ```powershell
   ollama pull qwen3:4b-instruct
   ```

3. Open Chatbot and select an installed model. If Ollama is not detected, open **Settings** and refresh the connection.

Chatbot connects to Ollama at `http://127.0.0.1:11434`. The initial model download requires internet access; the application sends chat requests to the local Ollama service.

## Run from source

Install the .NET 10 SDK (or a compatible newer SDK) on Windows, then run the following from the repository directory:

```powershell
dotnet run --project Chatbot.csproj --configuration Release
```

## Project structure

- `Models/` — chat conversations, turns, and message context.
- `Services/` — asynchronous Ollama HTTP client and response handling.
- `UI/` — windows, message presentation, Markdown rendering, and shared visual components.
- `Assets/` — application icon.

## Data and current limitations

Conversation history and drafts remain in application memory and are cleared when the application closes. Persistent history and external AI provider API keys are not implemented in this preview. Model files are managed by Ollama separately.

## Screenshot

The screenshot shows Chatbot v0.1.0 displaying a formatted C# explanation generated locally by Qwen3 4B Instruct.

![Chatbot v0.1.0 with a formatted Qwen3 4B Instruct reply](docs/screenshots/chat.png)
