# Chatbot

Chatbot is a Windows Forms desktop application for multi-turn conversations with local language models through Ollama and cloud models from OpenAI, Anthropic, and Google Gemini.

Local inference with Qwen3 4B Instruct has been verified end to end. Cloud integrations have been tested with simulated HTTP responses; live cloud requests require a valid API key.

## Features

- Local Ollama connection with model selection and connection status.
- OpenAI, Anthropic, and Gemini connections with editable model IDs and masked API key fields.
- Independent conversations with provider-specific models, persistent local history, and drafts.
- Conversation renaming, deletion, and live search across titles and messages.
- Message copying with the original Markdown content preserved.
- Regeneration of the latest assistant response, including retries after failed requests.
- Inline editing of sent messages with conversation rewind.
- Context-aware replies, including stateless Gemini conversation steps.
- Live streaming responses from all four providers, with cancellation and provider-specific error feedback.
- Retention of partially generated text when a new response is stopped.
- In-app settings for provider connections and per-conversation model parameters.
- Optional system instructions to customize the assistant's role or behavior independently in each conversation.
- Conversation export to Markdown or plain text.
- Markdown rendering for assistant replies, including headings, emphasis, and lists.
- Dedicated code cards with language labels, syntax highlighting, horizontal scrolling, and code copying.
- Resizable chat sidebar and automatic restoration of window size, position, and maximized state.
- Responsive conversation layout with selectable assistant text and themed native window controls.
- Windows high contrast support across conversations, settings, and formatted content.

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

3. Open Chatbot and select an installed model. If Ollama is not detected, open **Settings → Providers & models** and select **Refresh connection**.

Chatbot connects to Ollama at `http://127.0.0.1:11434`. The initial model download requires internet access. Local chat requests go to the Ollama service on the same device.

## Cloud provider setup

1. Obtain an API key from your chosen provider.
2. Open **Settings → Providers & models**, select **OpenAI • Cloud**, **Anthropic • Cloud**, or **Gemini • Cloud**, then enter the model ID and API key.
3. Select **Apply** to open a conversation with that provider and send a message. For an existing cloud conversation, re-enter its API key after restarting the application.

Cloud requests require an internet connection and may incur API usage charges. Model availability and usage limits depend on the provider and the API account.

## Model parameters

In **Settings**, choose a provider in **Providers & models**, then open **Model parameters**. Select **Apply** to save the connection and parameters together. Use **Cancel** or the back arrow to return to your conversation without applying changes. New conversations inherit the previous model parameters when the provider stays the same.

| Provider | Parameters |
| --- | --- |
| Ollama | Context length (1,024–32,768 tokens), optional temperature (0–2), optional maximum output tokens (1–16,384) |
| OpenAI | Optional maximum output tokens (16–16,384), reasoning effort for GPT-6 Luna |
| Anthropic | Maximum output tokens (16–16,384; default: 4,096), reasoning effort for Claude Haiku 5.5 |
| Google Gemini | Optional maximum output tokens (16–16,384), thinking level for Gemini 3.5 Flash-Lite |

Cloud reasoning settings are enabled only for the documented built-in model IDs. Custom models retain their own reasoning defaults. The available output budget may also be consumed by internal reasoning. Larger local context lengths may require more RAM or VRAM.

## System instructions

Open a conversation's three-dot menu and select **System instruction…** to customize how the assistant responds. For example:

> Act as a C# tutor. Explain concepts with short examples and ask a follow-up question.

Select **Apply** to save the instruction. Use **Clear** and then **Apply** to return to the model's default behavior. The instruction is optional and limited to 4,096 characters. A sparkle beside the conversation name indicates that an instruction is set.

Instructions are saved locally with their conversation and are not inherited by new chats. They apply to future requests, including regeneration and message editing, without changing previous messages. All four providers are supported, and instructions cannot be changed for a conversation while its response is being generated.

## Run from source

Install the .NET 10 SDK (or a compatible newer SDK) on Windows, then run the following from the repository directory:

```powershell
dotnet run --project Chatbot.csproj --configuration Release
```

## Project structure

- `Models/` — conversations, provider/model settings, window placement, turns, and message context.
- `Services/` — streaming HTTP clients, local conversation and window storage, and conversation export.
- `UI/` — windows, settings, message presentation, Markdown rendering, and shared visual components.
- `Assets/` — application icon.

## Conversation and message management

Use the sidebar search to find conversations by title or message content. The three-dot menu on a conversation lets you rename it, edit its system instruction, export it, or delete it. Export saves the selected conversation as a Markdown (.md) or text (.txt) file, preserving messages and response status without including drafts, system instructions, provider-specific internal metadata, or API keys.

- **Copy message** — copies the original text of a user message or available assistant response to the clipboard. Assistant responses retain their Markdown source.
- **Regenerate response** — requests another answer to the latest user message using the preceding conversation context. The previous response is retained if the request fails or is stopped.
- **Edit message** — opens an inline editor for a sent user message. Select **Save and resend** to request a new answer, or **Cancel** to leave the conversation unchanged. Editing an earlier message rewinds the conversation: later turns are removed only after the replacement response is successfully generated and saved.

These actions work with all four supported providers. Editing and regeneration are disabled while a response is being generated.

### Writing and streaming

Press **Enter** to send or **Shift+Enter** to insert a new line. The message field grows as you type and scrolls once it reaches six lines.

Responses appear as they are generated. Select **Stop** to cancel a request. A stopped new response retains the text received so far and is excluded from the context used for future responses. Stopping a regeneration or edit preserves the original conversation. Output-limit and interruption notices are shown separately from the response text.

Completed or stopped responses are rendered as Markdown. Fenced code blocks have a language label and a dedicated **Copy code** action that copies only the code. Long code lines scroll horizontally within the block. Syntax highlighting supports C#, C/C++, Java, Python, JavaScript, TypeScript, JSON, Bash, PowerShell, and SQL; other languages remain plain text.

## Conversation history

Conversations, replies, drafts, provider/model selections, model parameters, system instructions, and the active conversation are saved automatically to `%LOCALAPPDATA%\Chatbot\conversations.json` in the local Windows user profile. History is stored as plain JSON. Each cloud provider has its own session-only API key, which must be entered again after restarting the application.

A response interrupted by closing the application is marked as interrupted when restored. The application protects the previous history file during writes and disables saving for the session if a saved file cannot be read.

Messages, system instructions, and conversation context in cloud conversations are sent to the selected provider. Cloud services may process or retain data according to their terms. Model files are managed by Ollama separately.

## Window and sidebar

On the first launch, Chatbot opens centered at roughly 75% of the current monitor’s usable width and height. Its normal size and position, as well as its maximized state, are saved in `%LOCALAPPDATA%\Chatbot\window-placement.json` when it closes. Saved bounds are adjusted if the display configuration changes.

Drag the right edge of the chat sidebar to resize it. It starts at 300 px at 100% display scaling and normally ranges from 264 px to one third of the usable window width. Chatbot remembers your preferred width when it closes and restores it as space permits.

Resizing the window keeps the current message in view. If you are at the end of the conversation, Chatbot continues following the latest response. Themed scrollbars appear when the chat list, transcript, settings, or text editor needs more space.

## Windows high contrast

Chatbot follows the active Windows contrast theme. Conversations, settings, menus, text fields, and code blocks use system colors, and scrollbars use the native Windows appearance.

You can switch contrast themes while Chatbot is open. Your active conversation, draft, text selection, and scroll position are preserved.

## Automated packaging

The [Windows packaging workflow](.github/workflows/package-windows.yml) builds a Windows x64 ZIP with .NET 10. It can be run manually from GitHub Actions, and published version releases automatically receive the generated ZIP. Conversation history, API keys, and model files are excluded from the package.

## Screenshots

These screens show an example local conversation with highlighted C# code, the in-app Gemini connection page with a masked test key, and the model parameters tab.

![Chatbot conversation showing themed scrollbars and a highlighted C# code block](docs/screenshots/chat.png)

![In-app Gemini connection settings](docs/screenshots/cloud-settings.png)

![In-app output and reasoning parameters](docs/screenshots/model-parameters.png)
