<div align="center">

<img src="src/Lexnip.App/Assets/logo.targetsize-96.png" alt="Lexnip" width="72" height="72">

### Lexnip

**Look up English words and phrases without leaving your game.**

**[Windows downloads](https://github.com/huuthanh21/lexnip/releases)** · [How to use](#use-lexnip) · [Build from source](CONTRIBUTING.md#build-and-run)

</div>

---

Point at text in any windowed or borderless Windows game or app. Lexnip runs OCR locally on your device, keeps your game focused, and shows an English definition plus a translation in your chosen language—using your existing Gemini or ChatGPT account with no API key required.

![Lexnip highlights "eyrie" in dialogue from The Battle for Wesnoth and shows its English definition and Vietnamese meaning.](docs/images/lookup.webp)

*Game screenshot: [The Battle for Wesnoth](docs/images/README.md), with the Lexnip overlay added.*

## Get Lexnip

Requires Windows 10 (2004+) or Windows 11 on x64. No build tools, dev certificate, or Windows OCR language pack required.

1. Download `Lexnip-<version>-win-x64-Setup.exe` from [Releases](https://github.com/huuthanh21/lexnip/releases).
2. Run Setup (unsigned, so SmartScreen may warn), then open **Lexnip** from Start.

See [installation and updates](docs/installation.md#setup-exe) or [build from source](CONTRIBUTING.md#build-and-run).

## Use Lexnip

1. **Connect a provider** in **Settings → Accounts**, then pick your provider and translation language (Vietnamese by default) in **Settings → Lookup**:
   - **Gemini** *(default)*: install the [Antigravity CLI](https://antigravity.google/docs/cli/) (`agy`) and run `agy login`.
   - **ChatGPT**: sign in directly in Lexnip.
2. **Look up text** *(mouse lookup keeps the game focused)*:
   - **Word**: point at a word and press **Ctrl + Mouse Forward**.
   - **Phrase** *(up to 15 words)*: press the shortcut away from text, then click a word or drag across a phrase (**Esc** cancels).
3. **Explore & dismiss**: reveal the word translation, switch to **Usage & examples**, press **Esc** to close, or trigger the shortcut again to recapture.

Closing Settings keeps Lexnip in the system tray (**Quit** in the tray menu to exit). Shortcuts, provider, and model can be changed in Settings.

### Translate context

Select **Translate context** to translate the full passage alongside the original English text.

![The original English dialogue and its Vietnamese translation, with "eyrie" and "tổ" highlighted.](docs/images/context-translation.webp)

### Gamepad lookup

Connect one Xbox controller and enable **Gamepad shortcut** in Settings. (Binding the Xbox Guide button requires [Microsoft GameInput](https://learn.microsoft.com/en-us/gaming/gdk/docs/features/common/input/overviews/input-nuget) and may conflict with Game Bar or Steam.)

- **Left stick** points · **Right stick** scrolls
- **Tap A** to look up a word · **Hold A + Left stick** to select a phrase
- **B** cancels a drag, returns to selection, or closes (focus returns once controls are released)

### Freeze game during lookup

Optional setting for offline games (mouse and gamepad). Suspends the foreground app after capturing text and resumes it when you dismiss the lookup or switch apps.

## Privacy

Lexnip never uploads screenshots. It sends only the captured text group—plus the source app's executable name and window title when available—to your chosen provider. Gemini via `agy` stores conversations locally. See [what Lexnip sends and stores](docs/privacy.md).

## Development

See [CONTRIBUTING.md](CONTRIBUTING.md) for local builds, checks, releases, and bug reports: [`src/Lexnip.App`](src/Lexnip.App) (UI, overlay, input, capture, OCR), [`src/Lexnip.Connection`](src/Lexnip.Connection) (providers, accounts), and [`tests`](tests).

## License

MIT ([LICENSE](LICENSE)). Third-party components retain their own licenses; see [OCR notices](src/Lexnip.App/Assets/Ocr/NOTICE.txt).
