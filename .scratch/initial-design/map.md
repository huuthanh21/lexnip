# Lexnip initial design

## Notes

- October 11, 2026, 12:57 +07:00: [Ticket 04](issues/04-direct-lookup.md) is resolved on its authorized agent criteria. The integrated WinUI/native app passed 18 controller/input assertions, a clean Release build, and real controlled-desktop OCR-to-Luna definition smoke using the same saved plan account without consent. One capture/OCR took 136.4 ms; first meaning arrived at 2865.7 ms; completed presentation at 5025.8 ms. Own-UI exclusion/restoration, outside dismissal and hook cleanup passed. A real inherited AppData virtualization issue was fixed by moving the shared DPAPI/owner-only connection to `%USERPROFILE%\.lexnip\connection`, preserving the verified host/client and model choices; 68 connection checks and fresh real reuse also passed. Sparse identity relocation now reinstalls the same signed package with rollback; the original diagnostic registration was restored. Physical game acceptance and the overall spec remain unresolved under 08.

- October 11, 2026, 12:40 +07:00: [Ticket 03](issues/03-chatgpt-plus-feasibility.md) is resolved. Actual renewal replaced and persisted both tokens while preserving Lexnip's registration, host, model/effort and plan permission; a second independent process used the saved replacement without consent. Completed structured definitions began at 3557.3 ms (renewal process, missed target) and 2449.7 ms (independent reuse). Both passed; the user's richer-content/delay acceptance was already recorded. Release: zero warnings/errors; 65 regression assertions passed. All three feasibility gates now pass. Tickets 04–08 remain unstarted.

- October 11, 2026: User refined [ticket 03](issues/03-chatgpt-plus-feasibility.md) definitions to include fuller contextual meaning, part of speech, usage labels, synonyms, IPA and CEFR, and requested CEFR shown without an Estimated label. The prototype now uses strict Structured Outputs and typed validated fields, streaming meaning first. Real plan-backed structured responses completed for four samples and in a fresh process. Release has zero warnings/errors; 65 assertions and visible-window smoke passed. The user accepted the richer content and delay. Attended first definition was 2077.6 ms; earlier richer requests missed the target at 4486.8 and 7755.6 ms. The model split remains Luna / none for definitions and Sol / low for clicked translation. Only real renewal remains pending at the authorized 12:39 automatic check. Requirements are recorded in the spec; tickets 04–08 remain unstarted.

- October 11, 2026: [Ticket 03](issues/03-chatgpt-plus-feasibility.md) remains ready-for-human and unresolved on `integration/initial-design`. A standalone WPF check window and reusable C# connection module passed 54 synthetic assertions and a visible-window smoke (Release: zero warnings/errors). Official consent, granted plan permission, the live seven-model catalog, completed real inference and encrypted fresh-process reuse passed. The user rejected initial delay and GPT-5.6-Luna, permitting GPT-6.1-Sol or GPT-6-Luna and preferring Sol's translation quality. The final split uses Luna / none for definitions and Sol / low for clicked translation; repeated per-click catalog discovery is removed and model changes are saved during selection. Final attended definitions began at 2044.0 ms (volition) and 4054.3 ms (inland, missed target); inland's Sol translation completed at 3508.1 ms. The user explicitly accepted this split's quality and delay. Only actual renewal remains pending. The user authorized automatic real renewal/reuse verification and a report at 12:39 PM Asia/Saigon on October 11, after the provider's first allowed time of 12:38:43. Tickets 04–08 remain unstarted.

- October 11, 2026: [Ticket 02](issues/02-monitor-ocr-context.md) is resolved on `integration/initial-design`, with prototype code preserved in `d831717`. The user completed the supplied game checklist: “Done. I think it works pretty well.” Ten actual game activations at 2560×1440/96 DPI measured 230.7–298.4 ms capture-plus-OCR total, averaging 247.0 ms; each captured once, hid Lexnip UI during capture, and met the one-second target. Quit removed hooks and destroyed the overlay. Agent checks passed 35 OCR assertions, 33 overlay/input regressions, and visible WinUI launcher exclusion/lifecycle smoke. Exact game mode and optional additional-monitor coverage were not separately reported. The user approved the dedicated certificate's UAC trust setup. Captures/text stay in memory; no game screenshots were retained. Tickets 03–08 remain untouched.

- October 11, 2026: [Ticket 01](issues/01-live-game-overlay.md) is resolved after the user confirmed all six physical-game checklist items passed and accepted the expected top-left sample layout. Git baseline `98a3c1c`; working prototype commit `514bed4` on `integration/initial-design`. Installed a local .NET 10 SDK and passed 33 assertions plus the shell lifecycle smoke check (Release: zero warnings/errors). Ordinary WinUI transparent XAML remained black over a changing fixture; the chosen native overlay showed the fixture clearly and live at 2560×1440/96 DPI. Exact game mode, scaling value, and optional additional-monitor coverage were not separately reported. Commands, evidence, and the game checklist are in the ticket and [prototype README](../../prototypes/OverlayPrototype/README.md). No other ticket has started.

- October 11, 2026: User authorized an attended 01–03 phase followed by autonomous implementation. Updated the tickets and added [the execution strategy](implementation-strategy.md); implementation has not started.

- The user wants an application inspired by Lookupper, motivated by its free AI request limits and paid Anki integration.
- The user confirmed shared understanding, approved the spec, and approved the eight-ticket breakdown on October 11, 2026. The design interview and ticket publication are complete. Implementation has not started.
- Current official Lookupper Windows documentation says Anki file export became free in 2.0.5 on October 7, 2026; one-click sync remains Pro: https://lookupper.com/docs/changelog/windows/
- Official OpenAI documentation describes ChatGPT plan usage through Sign in with ChatGPT for eligible Plus/Pro users, including local personal projects and open-source apps: https://developers.openai.com/siwc/token-sharing-open-source
- The user has ChatGPT Plus and has agreed to pursue official ChatGPT sign-in, starting with a feasibility check of account access and lookup latency. Account capability has not been tested.
- The earlier direct-lookup restriction against whole-screen OCR has been replaced: complete context matters more than limiting OCR scope. Both hotkey paths now use monitor-wide OCR internally, while the direct-versus-selection presentation remains distinct.

## Decisions-so-far

- [Ticket 07](issues/07-settings-connection.md) resolved: native tray Settings/Quit, stable shortcut persistence with exact chord rebinding, protected local sign-out and returning official connection UI. Release builds cleanly;47 focused assertions and native hidden-startup/close-to-tray/reopen/Quit smoke pass. Isolated DPAPI/synthetic HTTP checks preserve the working grant. Physical game rebinding/process persistence and real sign-out/browser reconnection remain in08.

- [Ticket 04 resolved](issues/04-direct-lookup.md): use `src/Lexnip.App` as the integrated WinUI shell/native definition overlay, linking tested prototype native capture/OCR/context source. Definitions explicitly use verified Luna / none, provisional meaning first and completed validated metadata; CEFR displays the level alone. Immutable generation-scoped controller state, cancellation and partial feature hooks provide the base for 05–07. Reuse the same dedicated connection through the stable DPAPI store and retain the same sparse family/application identity. Run `scripts/lexnip.ps1`; real native smokes/registration changes run serially. 04 completion establishes agent acceptance only; final game acceptance remains in 08.

- [Ticket 03 resolved](issues/03-chatgpt-plus-feasibility.md): use official ChatGPT plan-authorized Responses, GPT-6-Luna / none for richer structured English definitions and GPT-6.1-Sol / low for clicked Vietnamese translation. The user accepted content and latency variability; display CEFR without an Estimated label. Reuse `src/Lexnip.Connection` and the same Lexnip client/host identity, with owner-only DPAPI storage outside Git and serialized rotating-token renewal. Real renewal plus independent fresh-process inference passed. Preserve the runnable prototypes on `integration/initial-design`; tickets 04–08 remain unstarted and the overall spec remains incomplete.

- [Ticket 02 resolved](issues/02-monitor-ocr-context.md): use local English Windows.Media.Ocr with signed sparse package identity, physical monitor coordinates, and captured-line geometry/punctuation to reconstruct sentence and nearby block context. The user accepted recognition, alignment and context in the tested game scenes; ten activations met the one-second capture-plus-OCR target. Preserve the runnable prototype on the integration branch. The context heuristic is accepted for the tested scenes, not a guarantee for every layout. Ticket 03 subsequently passed its ChatGPT gate; the overall spec is incomplete.

- [Ticket 01 resolved](issues/01-live-game-overlay.md): use a WinUI 3 shell with a native Win32 layered, color-keyed, topmost, nonactivating selection overlay. The visible sample panels occupy the top-left; the transparent window and selection interception span the cursor monitor. Agent checks and the user-confirmed Disco Elysium checklist passed. Preserve working code on `integration/initial-design`; all three feasibility gates subsequently passed, and the overall spec is incomplete.

- Attend actual overlay/input, game OCR, and ChatGPT-account feasibility checks in tickets 01–03. Preserve working code and a reusable secure connection on the integration branch before autonomous implementation.
- Resolve tickets 04–07 on implementation and agent verification; their physical game acceptance is consolidated in 08. Use implement-spec with the explicit scope override in [the strategy](implementation-strategy.md), prepare 08's build/checklist, and leave 08 unresolved for final human acceptance. The product requirements and eight-ticket dependency graph are unchanged.

- The product is called Lexnip.
- Build for the user's personal daily use first.
- V1 supports Windows only.
- V1 supports the lookup workflow: point at unfamiliar text, press a hotkey, and receive its meaning in context.
- Look up English words and provide word definitions in English.
- Support sentence translation into Vietnamese, primarily when the English definition is insufficient. A "Translate sentence" button translates the original English sentence containing the word only when clicked, showing the translation in the same overlay.
- The definition overlay shows the word, part of speech, a precise dictionary-style contextual English meaning, original source sentence, applicable usage labels and synonyms, plus IPA and CEFR when available. The user requested CEFR shown without an Estimated label. Definitions use strict Structured Outputs with validated fields and streamed meaning first; see the revised spec and ticket 03 evidence.
- OCR runs locally. Only the lookup target and nearby recognized text are sent to ChatGPT; screenshots stay on the user's computer.
- Disco Elysium is the primary application for v1 acceptance checks.
- Anki integration is outside v1.
- Lookup targets are single words in v1; phrase selection and dragging across multiple words are outside scope.
- On each hotkey press, recognize the monitor containing the cursor. If the cursor is over a recognized word, perform a direct lookup and show only that word's definition overlay. This path does not enter selection mode.
- A direct-lookup definition overlay closes on Esc or a click outside it.
- If the cursor is not over text, recognize the entire screen and enter selection mode, allowing the learner to choose a word. Selection mode remains available after a result so another word can be selected, until Esc dismisses the mode.
- Clicking another recognized word in selection mode replaces the definition; Esc closes the selection mode and its definition overlay together.
- Do not freeze the displayed screen during selection mode.
- Selection mode intercepts mouse clicks, including blank-space clicks, so selecting words cannot advance the game dialogue. Esc returns control to the game.
- "Entire screen" means the monitor containing the cursor.
- Recognize that monitor once when selection mode opens. The underlying screen stays live; recognized word positions and context refresh only on another hotkey press. Clicking uses the captured word and context directly, with no local recapture, text-change detection, or automatic validation.
- Use ChatGPT as the only source of word definitions in v1. Conventional offline dictionaries are deferred.
- Saved vocabulary and lookup history are outside v1.
- Editing/correcting OCR output is outside v1; reconsider it if recognition errors become a practical problem.
- Selecting another word replaces the current lookup immediately, discarding any late result for a previous selection.
- Windowed/borderless Disco Elysium is sufficient for v1. Exclusive fullscreen is outside the initial compatibility target.
- Initial performance targets are OCR within one second and first definition text within three seconds, with an immediate loading indicator. Measure these during feasibility checks; they are targets rather than guarantees.
- If ChatGPT is unavailable because of connectivity or subscription limits, show the reason and offer Retry, keeping selection mode available.
- The default configurable activation shortcut is Ctrl + the mouse Forward button (Button 5), replacing the proposed Alt+Q default.
- Pursue official ChatGPT sign-in for the initial AI integration, subject to a feasibility check. Do not impose Lexnip's own daily lookup quota; provider limits still apply.
- Evaluate WinUI 3 first with a small game-overlay prototype before selecting the final UI framework. Keep WPF available if it makes the required overlay substantially simpler.
- Launch manually and run in the system tray, with settings and Quit; automatic startup is deferred.
- Use the nearby text block containing the lookup target as ChatGPT context. Vietnamese translation covers the containing sentence, or the captured dialogue block when punctuation does not clearly separate sentences.
- The approved v1 specification is [spec.md](spec.md). The AI integration decision is recorded in [ADR 0001](../../docs/adr/0001-chatgpt-plan-for-v1.md).
- Consume the activation chord and its matching release, while passing ordinary Forward input through normally.
- Published [eight local tickets](tickets.md) with the approved dependency edges and explicit agent-work versus human-verification responsibilities. All start ready-for-agent; none is claimed or resolved. The initial frontier is 01, 02, and 03.

- [Ticket 05](issues/05-selection-mode.md) implements selection from the activation snapshot, balanced click interception, cancellation and explicit refresh. 33 lookup/input checks and a real changing-desktop OCR fixture passed (119.5/90.0 ms, capture counts 1 then 2, overlay excluded). Physical game selection and cross-feature acceptance remain in 08.
- [Ticket 06](issues/06-sentence-translation.md) adds on-demand Vietnamese translation of the captured sentence, retaining the English source and definition through loading, result, failure, and Retry. Offline cancellation/fallback checks and a direct native overlay check with real inference passed; physical in-game verification remains in 08.

## Fog

- After the attended feasibility phase, fresh browser consent is an exceptional blocker if the working grant expires or is revoked. Agents cannot guarantee an indefinitely unattended account connection. Routine game checks for 04–07 are deferred to 08; final acceptance still requires the user.

- Agents can build the prototypes and workflows. The user completes official browser sign-in/consent and verifies physical input, capture, and overlay behavior in Disco Elysium using a runnable handoff. Native desktop/game control is not available in this chat.
- Overlay transparency/input and real game OCR quality/latency passed their feasibility gates in 01–02. Ticket 03 verified actual Plus-account permission, visible models, completed structured inference, real rotating-token renewal, secure independent-process reuse and user acceptance of the richer content/model split. The integrated game workflow and final app acceptance remain future work. WinUI 3 with the native Win32 overlay is the verified UI approach.

## Technical findings (not decisions)

- The read-only environment check found Node 24.19.0 and .NET/Windows Desktop runtimes, but no .NET SDK; Rust tooling was not found on PATH.
- Windows.Media.Ocr supports recognized word bounds and arbitrary bitmap inputs, allowing cursor-local OCR. Desktop use requires package identity according to Microsoft: https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr
- English OCR availability and maximum supported image dimensions need runtime checks: https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr.ocrengine
- A native transparent topmost overlay is a candidate for the live selection display. Input routing needs deliberate hit testing so word clicks do not activate the game beneath: https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features
- Capture support does not establish ordinary overlay visibility over exclusive full-screen games. Windowed/borderless is the agreed initial compatibility target; Disco Elysium behavior still needs validation.
- Microsoft documents WPF MSIX packaging and WinRT access from desktop .NET apps; native C#/.NET 10 WPF with MSIX is a supported candidate for Windows.Media.Ocr: https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/dotnet/package-app and https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/winrt-apis-desktop-apps
- .NET 10 is LTS through November 2028: https://learn.microsoft.com/en-us/dotnet/core/releases-and-support
- Official ChatGPT sign-in is a documented OAuth protocol, with raw HTTP inference examples; a C# implementation is a viable inference from the protocol, not a requirement to use Electron: https://developers.openai.com/siwc/token-sharing-open-source/sign-in and https://developers.openai.com/siwc/token-sharing-open-source/models-and-inference
- WPF remains actively updated in .NET 10, including performance and Fluent styling work: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net100
- Microsoft recommends WinUI 3 for new native Windows desktop apps: https://learn.microsoft.com/en-us/windows/apps/winui/winui3/
- Windows.Media.Ocr is a Windows Runtime API rather than a WPF feature. Supported desktop usage depends on package identity; the UI-framework choice is separate.
- WPF explicitly exposes transparent borderless windows through AllowsTransparency, which motivated the overlay-focused recommendation: https://learn.microsoft.com/en-us/dotnet/api/system.windows.window.allowstransparency?view=windowsdesktop-10.0
- Ctrl + Forward can be implemented with WH_MOUSE_LL. RegisterHotKey is keyboard-only; a native mouse hook can consume the activation chord and pass ordinary Forward events through. The user accepted that input-consumption behavior with the spec: https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc
- WinUI topmost/HWND support does not establish true-transparent XAML rendering. The official repository still tracks transparency proposals, reinforcing the agreed overlay-first feasibility gate: https://github.com/microsoft/microsoft-ui-xaml/issues/1247 and https://github.com/microsoft/microsoft-ui-xaml/issues/11134
