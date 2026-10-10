# 02: Prove monitor OCR and reconstruct lookup context

Status: resolved
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable local prototype that captures the cursor's monitor on explicit activation, identifies a selected English word, and displays its captured sentence and nearby dialogue block without calling an AI provider.

## Acceptance criteria

- [x] Establish package identity and check English Windows OCR support and supported image dimensions; report missing prerequisites clearly.
- [x] Capture/OCR once per explicit activation; do not freeze the displayed screen or add polling, click-time capture, or change detection.
- [x] Map recognized word positions correctly across display scaling and monitor coordinates, including any image resizing required by OCR limits.
- [x] Reconstruct the nearby text block and containing sentence from actual Disco Elysium dialogue; use the block when punctuation is unclear and never invent off-screen text.
- [x] Keep captures local and exclude the prototype's own UI from capture.
- [x] Measure OCR time against the one-second target and record recognition/context results from game dialogue.

## Execution and human checkpoint

Agents implement capture/OCR, exercise reconstruction and coordinate mapping with local fixtures, and instrument latency. The user supplies a real game session for checking actual dialogue recognition and game capture. Game captures used as explicit test fixtures remain local; this does not add production screenshot or lookup-history persistence.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Comments

- October 11, 2026: User completed the supplied game checklist and reported, “Done. I think it works pretty well.” Agent read the attended session's actual activation timings and cleanup diagnostics. Ticket 02 is resolved; no further ticket was started.

- October 11, 2026: User authorized ticket 02 on the existing `integration/initial-design` branch. Agent prepared the Windows OCR/capture prototype and checks; game acceptance was pending at that point. Scope was ticket 02 only.

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md), record real game recognition/context and timing evidence, and resolve this gate only after its human checks pass. Preserve reusable capture/OCR code and explicitly approved local fixtures for later automated verification.

- October 11, 2026: Agent preparation completed on `integration/initial-design`; this gate remains unresolved pending the game checklist below. User approved the dedicated development certificate's UAC trust setup. Tickets 03–08 were not started. Native implementation, the integration branch, and required checks override the prototype skill's generic HTML/throwaway-branch/no-check defaults.

## Agent preparation and evidence

The ticket-02 mode extends the verified WinUI 3 shell/native overlay. Explicit activation captures the cursor monitor in memory, runs English `Windows.Media.Ocr` off the hook/message thread, and outlines recognized positions over the live game. Cursor hits and clicks display captured sentence/block without AI calls. Clicks reuse the exact snapshot; refresh/Esc discard stale results. No game fixture or screenshot has been saved. Diagnostic logs contain timing/counts/coordinates/lifecycle, without recognized game text.

- Signed sparse package identity: `Lexnip.Prototype_0.2.0.0_neutral__b0hzhfm474tr8`, application `Prototype`, publisher `CN=Lexnip Development`. Registration is per user. After the user's UAC approval, the dedicated public signing certificate is trusted in LocalMachine/TrustedPeople; the non-exportable private key stays in CurrentUser/My. Generated certificates/packages are outside Git.
- Runtime: Windows 11 build 26300; English OCR `en-US`; reported `MaxImageDimension=10000`. Larger monitors scale proportionally; each coordinate axis maps back to physical monitor pixels without an extra DPI multiplier.
- Capture exclusion uses display affinity plus brief hiding of visible own windows and a compositor flush. No frozen screenshot is displayed. Both the visible WinUI launcher and native overlay were excluded and restored in the real shell check.
- Release build: zero warnings/errors. **35 OCR assertions passed**, including real monitor fixture OCR, refresh exclusion, actual 1280-wide downscaling and mapped word position, context fixtures, negative-origin/scaling cases, word-center/edge selection, capture counters, late-result dismissal and cleanup. **33 ticket-01 regression assertions passed**. Packaged OCR shell smoke, visible-launcher exclusion, and Quit with capture pending passed.
- Own-process text fixture, 2560×1440/96 DPI: initial capture **73.0 ms**, OCR **40.2 ms**, total **136.5 ms**; refresh capture **58.8 ms**, OCR **34.9 ms**, total **102.5 ms**. Visible-launcher shell check: **187.8 ms** total. These are desktop fixture measurements, **not game evidence**; actual game timings from per-activation `ocr-result` logs are recorded below. Repeated measurements vary.
- Context is a geometric/punctuation heuristic: adjacent aligned lines join; large gaps, columns, and numbered responses separate blocks. Clear punctuation selects the containing sentence; unclear terminal punctuation falls back to the captured block. Common abbreviations do not split sentences. Missing off-screen text is never invented. Rotated OCR beyond two degrees reports a limitation. Real game recognition/context acceptance is recorded in the human evidence below.
- A read-only WinUI TextBox crashed in the sparse package. Replacing it with a scrollable TextBlock fixed the actual shell check. WinUI 3/native Win32 remains the chosen approach.
- Commands, package setup, limitations and the physical checklist are documented in [the prototype README](../../../prototypes/OverlayPrototype/README.md). The SDK and runtimes are bundled/restored by the launch script. Logs and summaries are beside the build executable; this avoids inherited parent-package AppData virtualization encountered during agent preparation.

### Reproduce

From `C:\Repos\lexnip`, close another prototype before checks:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -Ocr
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -OcrChecks
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -AgentChecks -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -Ocr -Smoke -NoBuild
```

### Attended game checklist (user-confirmed completion)

- [x] Open windowed/borderless Disco Elysium dialogue, launch `-Ocr`, minimize the launcher, and activate away from text. Game stays live; green word boxes align with actual words and line edges.
- [x] Click three words across wrapped lines (centers/edges). Target, captured sentence and nearby paragraph match visible source; unrelated UI/response text is excluded. No click advances dialogue. Esc and restore the launcher to read a long block in full.
- [x] Try a second scene with multiple sentences and, if available, unclear punctuation or a visible fragment. Sentence boundaries/block fallback are sensible; no missing off-screen text is invented. Report recognition/context errors.
- [x] Refresh while the overlay is visible: snapshot/timing updates once; no Lexnip header/context/launcher text becomes a target. Word/blank clicks keep the snapshot. Esc allows advancing dialogue; the next activation captures the changed text.
- [x] Record capture/OCR/total timing against the one-second target. Agent recovered ten activations and 96 DPI from diagnostics; exact game mode and optional additional-monitor coverage were not separately reported.
- [x] Esc while loading and Quit restore game input; no late overlay reopens.

## Human evidence

On October 11, 2026, following the six-item game handoff, the user reported: **“Done. I think it works pretty well.”** This is the user's completion and qualitative acceptance of the game checks, including recognition, word alignment and captured context. No recognition/context failure was reported. No scene transcript, error-rate benchmark, screenshot fixture, or additional-monitor coverage was supplied; these are not inferred from the timing log. Exact game mode was not separately stated; compatibility is limited to the user's tested setup within the agreed windowed/borderless scope.

The normal `--ocr` process (PID 21220) started at 02:43:33 +07:00. Its attended activations ran from 02:45:23 to 02:48:52; Quit completed at 02:48:59. Every activation reported monitor origin (0,0), capture/image 2560×1440, DPI 96, `captureCount=snapshot`, `targetMet=True` and `ownUiHiddenDuringCapture=True`. Logs record multiple word/blank selections and Esc dismissals between activations, and final `hooksRemoved=True; windowExists=False`. No OCR/dispatch failure appears in this session. No captured game text was logged or retained.

| Activation | Recognized words / lines | Capture (ms) | OCR (ms) | Total (ms) |
| --- | --- | --- | --- | --- |
| 1 | 129 / 54 | 84.5 | 168.4 | 298.4 |
| 2 | 127 / 52 | 72.0 | 166.5 | 251.3 |
| 3 | 133 / 54 | 64.8 | 166.2 | 241.2 |
| 4 | 129 / 53 | 63.6 | 159.1 | 232.5 |
| 5 | 130 / 53 | 69.3 | 166.5 | 245.7 |
| 6 | 133 / 55 | 69.8 | 170.9 | 250.7 |
| 7 | 130 / 54 | 68.7 | 165.1 | 253.9 |
| 8 | 39 / 11 | 70.4 | 147.5 | 230.7 |
| 9 | 56 / 14 | 68.9 | 151.2 | 234.1 |
| 10 | 124 / 53 | 72.0 | 148.9 | 231.3 |

Total capture/OCR completion ranged **230.7–298.4 ms**, averaging **247.0 ms** across ten activations; all were below the one-second target. Total includes preparation/scheduling/context reconstruction overhead, so it exceeds the sum of capture and OCR phases. This measures OCR completion, not AI latency or exact display-presentation time.

## Answer

**Pass.** The user accepted actual Disco Elysium recognition, physical word mapping and captured sentence/block behavior. Ten real attended activations met the one-second OCR target, and diagnostics confirmed capture-on-activation, selection snapshot reuse, dismissal and Quit cleanup. Preserve the working code from `d831717` on `integration/initial-design`: signed sparse package identity, local English Windows OCR, proportional capture resizing/physical coordinate mapping, nearby-block/sentence reconstruction, and the verified WinUI 3/native Win32 overlay.

The geometry/punctuation heuristic is accepted for the tested scenes; this is not a guarantee of perfect recognition in every font/scene or on untested monitors. No game screenshots/history or AI provider calls were added. Commands and diagnostics are documented above. Ticket 03 remains unstarted and is the next feasibility gate; ticket 04 still requires 03, and tickets 04–08 were not started. The overall spec remains incomplete.
