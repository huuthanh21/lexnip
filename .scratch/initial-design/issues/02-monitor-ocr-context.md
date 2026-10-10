# 02: Prove monitor OCR and reconstruct lookup context

Status: ready-for-human
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable local prototype that captures the cursor's monitor on explicit activation, identifies a selected English word, and displays its captured sentence and nearby dialogue block without calling an AI provider.

## Acceptance criteria

- [x] Establish package identity and check English Windows OCR support and supported image dimensions; report missing prerequisites clearly.
- [x] Capture/OCR once per explicit activation; do not freeze the displayed screen or add polling, click-time capture, or change detection.
- [ ] Map recognized word positions correctly across display scaling and monitor coordinates, including any image resizing required by OCR limits.
- [ ] Reconstruct the nearby text block and containing sentence from actual Disco Elysium dialogue; use the block when punctuation is unclear and never invent off-screen text.
- [x] Keep captures local and exclude the prototype's own UI from capture.
- [ ] Measure OCR time against the one-second target and record recognition/context results from game dialogue.

## Execution and human checkpoint

Agents implement capture/OCR, exercise reconstruction and coordinate mapping with local fixtures, and instrument latency. The user supplies a real game session for checking actual dialogue recognition and game capture. Game captures used as explicit test fixtures remain local; this does not add production screenshot or lookup-history persistence.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Comments

- October 11, 2026: Agent preparation completed on `integration/initial-design`; this gate remains unresolved pending the game checklist below. User approved the dedicated development certificate's UAC trust setup. Tickets 03–08 were not started. Native implementation, the integration branch, and required checks override the prototype skill's generic HTML/throwaway-branch/no-check defaults.

## Agent preparation and evidence

The ticket-02 mode extends the verified WinUI 3 shell/native overlay. Explicit activation captures the cursor monitor in memory, runs English `Windows.Media.Ocr` off the hook/message thread, and outlines recognized positions over the live game. Cursor hits and clicks display captured sentence/block without AI calls. Clicks reuse the exact snapshot; refresh/Esc discard stale results. No game fixture or screenshot has been saved. Diagnostic logs contain timing/counts/coordinates/lifecycle, without recognized game text.

- Signed sparse package identity: `Lexnip.Prototype_0.2.0.0_neutral__b0hzhfm474tr8`, application `Prototype`, publisher `CN=Lexnip Development`. Registration is per user. After the user's UAC approval, the dedicated public signing certificate is trusted in LocalMachine/TrustedPeople; the non-exportable private key stays in CurrentUser/My. Generated certificates/packages are outside Git.
- Runtime: Windows 11 build 26300; English OCR `en-US`; reported `MaxImageDimension=10000`. Larger monitors scale proportionally; each coordinate axis maps back to physical monitor pixels without an extra DPI multiplier.
- Capture exclusion uses display affinity plus brief hiding of visible own windows and a compositor flush. No frozen screenshot is displayed. Both the visible WinUI launcher and native overlay were excluded and restored in the real shell check.
- Release build: zero warnings/errors. **35 OCR assertions passed**, including real monitor fixture OCR, refresh exclusion, actual 1280-wide downscaling and mapped word position, context fixtures, negative-origin/scaling cases, word-center/edge selection, capture counters, late-result dismissal and cleanup. **33 ticket-01 regression assertions passed**. Packaged OCR shell smoke, visible-launcher exclusion, and Quit with capture pending passed.
- Own-process text fixture, 2560×1440/96 DPI: initial capture **73.0 ms**, OCR **40.2 ms**, total **136.5 ms**; refresh capture **58.8 ms**, OCR **34.9 ms**, total **102.5 ms**. Visible-launcher shell check: **187.8 ms** total. These are desktop fixture measurements, **not game evidence**; per-activation `ocr-result` logs will supply game timings. Repeated measurements vary.
- Context is a geometric/punctuation heuristic: adjacent aligned lines join; large gaps, columns, and numbered responses separate blocks. Clear punctuation selects the containing sentence; unclear terminal punctuation falls back to the captured block. Common abbreviations do not split sentences. Missing off-screen text is never invented. Rotated OCR beyond two degrees reports a limitation. Real game speaker labels/paragraphs/truncation and recognition quality remain a human gate.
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

### Attended game checklist (pending)

- [ ] Open windowed/borderless Disco Elysium dialogue, launch `-Ocr`, minimize the launcher, and activate away from text. Game stays live; green word boxes align with actual words and line edges.
- [ ] Click three words across wrapped lines (centers/edges). Target, captured sentence and nearby paragraph match visible source; unrelated UI/response text is excluded. No click advances dialogue. Esc and restore the launcher to read a long block in full.
- [ ] Try a second scene with multiple sentences and, if available, unclear punctuation or a visible fragment. Sentence boundaries/block fallback are sensible; no missing off-screen text is invented. Report recognition/context errors.
- [ ] Refresh while the overlay is visible: snapshot/timing updates once; no Lexnip header/context/launcher text becomes a target. Word/blank clicks keep the snapshot. Esc allows advancing dialogue; the next activation captures the changed text.
- [ ] Report capture/OCR/total times for three activations, game mode and display scaling. Total target is one second; material misses require an explicit decision after diagnosis. Repeat on another monitor if used normally.
- [ ] Esc while loading and Quit restore game input; no late overlay reopens.

## Human evidence

Pending. Actual game mapping, context quality and latency remain unchecked. No Answer or resolved verdict is recorded until the user passes the checklist.

- October 11, 2026: User authorized ticket 02 on the existing `integration/initial-design` branch. Agent is preparing the Windows OCR/capture prototype and checks; actual game acceptance remains pending. Scope is ticket 02 only.

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md), record real game recognition/context and timing evidence, and resolve this gate only after its human checks pass. Preserve reusable capture/OCR code and explicitly approved local fixtures for later automated verification.
