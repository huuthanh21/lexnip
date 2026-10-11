# Lexnip v1

Approved by the user on October 11, 2026. The approved breakdown is published in the [local ticket tracker](tickets.md). Tickets 01–07 are resolved; ticket 08 is ready-for-human with a [verified build and checklist](final-acceptance.md). Final human acceptance and the overall spec remain incomplete.

Execution was adjusted with user authorization on the same date: the user attends feasibility tickets 01–03; tickets 04–07 use agent acceptance criteria; ticket 08 consolidates final physical game acceptance. Follow [the implementation strategy](implementation-strategy.md). Product requirements and feasibility gates are unchanged; the whole spec remains incomplete until final acceptance passes.

## Goal

A Windows app for personal English learning while playing Disco Elysium in windowed or borderless mode. It provides contextual English word definitions and optional Vietnamese translation of the source sentence, using the user's ChatGPT Plus plan through official Sign in with ChatGPT.

## Activation and OCR

- Default activation: Ctrl + mouse Forward (Button 5), configurable in settings.
- Each activation captures and OCRs the monitor containing the cursor once, locally.
- The game keeps running and remains visible. Do not display a frozen screenshot.
- If the cursor is over a recognized word, show only that word's definition overlay.
- Otherwise, enter selection mode with recognized words available to click.
- Selection mode uses the captured word positions, text, and context until another activation refreshes OCR. No continuous OCR, text-change detection, click-time recapture, or automatic validation.
- Selection mode intercepts mouse clicks, including blank-space clicks, so choosing words does not advance game dialogue.
- Esc closes selection mode and its definition overlay together, returning control to the game.
- A direct definition overlay closes on Esc or a click outside it.

## Definition and translation

- Targets are single English words. No phrase selection or dragging across words.
- Show the word, part of speech, a precise dictionary-style English definition of its contextual sense, and the original source sentence. Use one or two clear sentences with enough nuance to distinguish the sense; avoid vague simplifications and redundant retelling of the source.
- Include applicable usage labels and up to three sense-appropriate synonyms, IPA pronunciation when confidently available, and a CEFR level when available. Display the level alone (for example B2), without an Estimated label, as requested by the user; the level may be a model estimate. Omit uncertain pronunciation/level and irrelevant labels. These text details were requested by the user on October 11, 2026.
- Definitions use strict Structured Outputs with validated fields. Stream the meaning first, then render the remaining fields from the validated completed response; keep translation a separate clicked request.
- Context is the nearby text block containing the word, typically a dialogue paragraph. Do not send the whole monitor's OCR text as context.
- A "Translate sentence" button requests Vietnamese translation of the source sentence containing the word, displaying it in the same overlay.
- If sentence punctuation is unclear, translate the captured dialogue block instead.
- Use only visible captured source text; never invent missing off-screen text.
- ChatGPT is the only definition provider in v1. Screenshots remain local; only the lookup target and nearby recognized text are sent for inference.
- Selecting another word immediately replaces the current lookup. Ignore late results, including translations, belonging to a previous selection or a closed overlay.
- OCR-output editing is deferred until recognition errors demonstrate a need for it.

## Loading and failures

- Show a loading indicator immediately.
- Target OCR completion within one second and first definition text within three seconds of activation/selection. Measure both during feasibility checks; these are targets, not guarantees.
- Show connectivity, sign-in, or provider-usage-limit failures with a Retry action. Keep selection mode available when a request fails.
- Lexnip adds no daily request quota. ChatGPT account and app usage limits still apply.

## App lifecycle

- Launch manually and run in the system tray.
- Provide settings and Quit through the tray.
- Provide official ChatGPT sign-in and connection status, plus shortcut configuration.
- Automatic startup is deferred.
- Saved vocabulary, lookup history, Anki, conventional offline dictionaries, and exclusive-fullscreen support are outside v1.

## Architecture approach

Evaluate a C#/.NET native Windows implementation, starting with WinUI 3. Validate the game overlay before committing to the UI framework. WPF remains a fallback if its documented transparency support makes the required overlay substantially simpler; a WinUI app with a native Win32 overlay is also a candidate.

Windows.Media.Ocr is independent of the UI framework but requires desktop package identity. Plan an MSIX/package-identity development path, check installed English OCR support and image limits, and install required development tooling during implementation. Official ChatGPT sign-in and Responses inference are separate from the overlay framework.

Consume the recognized Ctrl + Forward activation chord, including its matched button release; pass ordinary Forward input through when the chord is not active. Dispatch OCR and network work outside the mouse hook.

## Feasibility gates

1. **Overlay/input:** Verify a clear live-screen overlay over borderless/windowed Disco Elysium, correct word-hit coordinates at the user's display scaling, Ctrl + Forward activation, intercepted selection clicks, refresh behavior, Esc dismissal, and restoration of game input.
2. **OCR:** Verify English recognition on actual Disco Elysium dialogue, sentence/text-block reconstruction, and latency for a monitor-sized capture. Confirm that Lexnip's own overlays do not contaminate refreshed captures.
3. **ChatGPT:** Complete official sign-in using the user's Plus account, verify permission for plan-backed requests, discover accessible models, and measure English-definition/Vietnamese-translation quality and latency. Select the model from verified access and measurements rather than assuming entitlement.

If a gate fails, document the result and revisit the affected decision before expanding the implementation.

## Acceptance scenarios

- Activate over a word: one definition overlay appears, without entering selection mode.
- Activate away from text: selection mode appears; click several words without advancing game dialogue.
- On-screen text changes: selection still uses its captured OCR snapshot until explicit activation refreshes it.
- Click Translate sentence: Vietnamese translation appears only after the request, alongside the English definition and captured source text.
- Switch words during loading: the previous answer cannot overwrite the new word's result.
- Close an overlay during loading: a late response cannot reopen it.
- Lose network access or hit a provider limit: show a useful failure and Retry; selection mode remains available.
- Quit: remove overlays and hooks, leaving game input available.

## References

- [Glossary](../../GLOSSARY.md)
- [ChatGPT integration decision](../../docs/adr/0001-chatgpt-plan-for-v1.md)
- [Research and interview notes](map.md)
