# Product

<!-- impeccable:product-schema 1 -->

## Platform

windows

## Users

Lexnip serves English learners who play Windows games and encounter unfamiliar words or phrases in dialogue, subtitles, or other on-screen text. The primary job is to understand a word or phrase and keep reading. Learners can also use Lexnip in other Windows apps.

## Product Purpose

Lexnip explains what an English word or phrase means where it appears. A lookup succeeds when the learner understands the lookup target and returns to the passage without leaving the game or retyping the text. If the surrounding English is still unclear, the learner can request a context translation of the captured source in their chosen translation language.

## Positioning

Lexnip is a contextual word and phrase lookup, not a screen translator. It recognizes text locally, ties the lookup target to its exact occurrence, and sends the lookup target and its captured context to the selected provider. The definition overlay appears next to the selection and keeps it highlighted. The same lookup returns the word definition and a word translation in the chosen translation language (Vietnamese by default). Context translation is a separate action and leaves the English definition and source available.

## Operating Context

- Lexnip runs in the Windows tray. Settings manages shortcuts, accounts, provider preferences, translation language, and optional startup at sign-in.
- The mouse shortcut starts a direct lookup over a word. Away from a word, it opens selection mode, where clicking a word or dragging across consecutive words in the same paragraph selects a lookup target. Mouse lookup does not take focus from the source application. Reactivating captures fresh text. Selecting another word or phrase within an active selection uses the same snapshot.
- The optional Xbox gamepad shortcut opens selection mode if Windows grants Lexnip focus. The gamepad pointer is separate from the mouse cursor and supports selecting a single word or dragging across a phrase. Lexnip returns focus after the player closes selection and releases the controls.
- The intended game setup is windowed or borderless. Optional game freeze is off by default and intended for offline play. If suspension fails, lookup still works.

## Capabilities and Constraints

- OCR runs on the device. Lexnip does not save screenshots or lookup history. The selected provider receives the text needed for the request, not the screenshot.
- Gemini is the default provider (via the Antigravity CLI) and ChatGPT is selectable. Each uses a separate account connection rather than a separately billed API key. Provider outages, limits, and account eligibility can prevent results. Lexnip offers Retry and does not switch providers automatically.
- The Windows setup EXE installs for the current user and does not require package identity. Local source installations and Lexnip Dev use development signing.

## Brand Commitments

The product name is Lexnip. The shipped icon appears in the executable, title bar, tray, and Windows package identity. Its master and asset notes are in [`src/Lexnip.App/Assets/`](src/Lexnip.App/Assets/README.md).

## Evidence on Hand

- [`docs/v1-release.md`](docs/v1-release.md) records V1 acceptance and the verified windowed or borderless Disco Elysium setup. It does not establish support for exclusive fullscreen or other games.
- [`src/Lexnip.App/README.md`](src/Lexnip.App/README.md) documents the native preview and test fixtures. The preview uses synthetic definitions and translations and does not capture the desktop or call a provider.

## Product Principles

1. Explain the word or phrase in the sense the learner just encountered.
2. Keep the learner in the source application. Do not make them copy text or switch windows to look up a word or phrase.
3. Explain in English first. Let the learner reveal the word translation without sending another request, or request help with the full passage.
4. Capture on explicit activation. Keep the captured text stable until the learner asks for a fresh lookup.

## Accessibility & Inclusion

The definition overlay supports Windows light, dark, and high-contrast colors. Lookup supports configurable mouse shortcuts and optional Xbox gamepad input.
