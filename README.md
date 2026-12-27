<img src="src/Lexnip.App/Assets/logo.targetsize-96.png" alt="" width="72" height="72" align="right">

# Lexnip

**Look up English words and phrases without leaving your game.**

Point at a word in a Windows game or app. Lexnip reads the text on your device and shows an English definition and a translation in your chosen language.

**[Windows downloads](https://github.com/huuthanh21/lexnip/releases)** · [How to use Lexnip](#use-lexnip) · [Build from source](CONTRIBUTING.md#build-and-run)

![Lexnip highlights "eyrie" in dialogue from The Battle for Wesnoth and shows its English definition and Vietnamese meaning.](docs/images/lookup.webp)

*Game screenshot: [The Battle for Wesnoth](docs/images/README.md), with the Lexnip overlay added.*

## Get Lexnip

Lexnip targets Windows 10 version 2004 or later and Windows 11 on x64. Use a windowed or borderless game.

1. Download `Lexnip-<version>-win-x64-Setup.exe` from [Releases](https://github.com/huuthanh21/lexnip/releases).
2. Run Setup, then open **Lexnip** from Start.

Setup is unsigned, so Windows can show a SmartScreen warning. No build tools, development certificate, or Windows OCR language pack are required. See [installation and updates](docs/installation.md#setup-exe) or [build from source](CONTRIBUTING.md#build-and-run).

## Use Lexnip

1. Open Lexnip and sign in under **Settings → Accounts**. Under **Settings → Lookup**, choose Gemini or ChatGPT as your provider. Gemini uses the [Antigravity CLI](https://antigravity.google/docs/cli/) and defaults to Helium Low. Install `agy` and sign in to Antigravity to use Gemini. Provider access depends on your account and can change.
2. Under **Settings → Lookup → Translation language**, type a language name or code and choose a suggestion. Vietnamese is the default. This setting applies to word and context translations for both providers.
3. Point at an English word and press **Ctrl + Mouse Forward**. For selection mode, press the same shortcut away from text. Click a word or drag across a phrase like "bite the bullet". Release to look it up, or press **Esc** while dragging to cancel. You can select up to 15 words across lines in the same paragraph. Mouse lookup keeps the original app focused.
4. Select **Reveal Vietnamese meaning** to see the word translation in the default language, or switch to **Usage & examples** for usage tips and example sentences. Both use the current lookup. Press **Esc** to dismiss the lookup, or use the shortcut again to capture fresh text.

Closing Settings keeps Lexnip in the system tray. Use **Quit** in the tray menu to exit. You can change the shortcut, provider and model in Settings.

### Translate the surrounding text

Select **Translate context** to open the **Context** tab and request a translation of the whole passage in your chosen language alongside the original text.

![The original English dialogue and its Vietnamese translation, with "eyrie" and "tổ" highlighted.](docs/images/context-translation.webp)

### Gamepad lookup

Connect one Xbox controller and turn on **Gamepad shortcut** in Settings. You can bind one button or two held together. The Xbox Guide button needs [Microsoft GameInput](https://learn.microsoft.com/en-us/gaming/gdk/docs/features/common/input/overviews/input-nuget) and can conflict with shortcuts in Game Bar or Steam.

Use the left stick to point and the right stick to scroll. Tap **A** to look up a word. Hold **A** and move the left stick to select a phrase. Release **A** to look it up, or press **B** while holding **A** to cancel. Press **B** to return to selection, then **B** again to close it. Gamepad lookup opens only if Windows grants Lexnip focus. Lexnip returns focus when you release the controls.

**Freeze game during lookup** is optional and intended for offline games. Lexnip captures the text before it suspends the foreground app and resumes the app when the lookup ends or you switch apps. If Windows denies suspension, lookup still works.

## Privacy

Lexnip does not send screenshots. It sends the selected text and surrounding context, plus the source app's executable name and window title when available, to the selected provider. If you use Gemini, the Antigravity CLI stores the conversation locally. See [what Lexnip sends and stores](docs/privacy.md).

## Development

See [CONTRIBUTING.md](CONTRIBUTING.md) for local development, regression checks, releases, and bug reports.

- [`src/Lexnip.App`](src/Lexnip.App): Windows tray, Settings, overlay, input, capture, and OCR.
- [`src/Lexnip.Connection`](src/Lexnip.Connection): provider connections, account storage, and response validation.
- [`tests`](tests): isolated connection checks and OCR fixtures.

## License

Lexnip's own code is under the [MIT License](LICENSE). Third-party components retain their own licenses. See the [OCR asset and runtime notices](src/Lexnip.App/Assets/Ocr/NOTICE.txt).
