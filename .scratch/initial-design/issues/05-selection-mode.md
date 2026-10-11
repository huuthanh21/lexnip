# 05: Deliver selection mode using the last OCR snapshot

Status: resolved
Type: task
Blocked by: 04

**What to build:** Activating away from text enters selection mode, where the learner can click multiple words and receive definitions while the game keeps displaying normally.

## Agent acceptance criteria

Verify selection behavior using controlled text surfaces, input checks, and focused state/request tests. The physical Disco Elysium pass belongs to ticket 08 and does not block resolution of this implementation ticket.

- [x] Reuse the activation's monitor OCR snapshot; clicking uses its word and context directly, without recapture, change detection, or validation.
- [x] Intercept word and blank-space mouse clicks while selection mode is open so they cannot advance dialogue.
- [x] Replace the definition immediately when another word is selected; late results cannot overwrite the latest selection.
- [x] Ctrl + Forward explicitly refreshes OCR and applies the agreed cursor-over-word/direct versus cursor-away/selection routing again.
- [x] Keep selection mode available after a definition or request failure; Esc closes selection and its definition overlay together.
- [x] Verify with a changing controlled text surface that recognized positions remain unchanged until explicit refresh and that Lexnip's overlays do not contaminate refreshed OCR.

## Execution and completion

Agents implement and test selection-state transitions, manual refresh, input interception, and stale-response handling using the overlay/input approach verified in ticket 01. No automatic text-change checks may be introduced as a testing shortcut.

Resolve when the agent acceptance criteria pass. Record the final-game scenarios for ticket 08: live dialogue, repeated word selections without dialogue advancement, blank-space interception, snapshot persistence, explicit refresh, and Esc restoration. No routine human checkpoint is required.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized consolidating later game checks into ticket 08. This ticket closes on implementation and automated verification; final physical game acceptance remains outstanding in 08. See [execution strategy](../implementation-strategy.md).

## Answer

Implemented snapshot selection in `src/Lexnip.App/Selection.cs`. Cursor-away activation displays recognized word underlines over the live desktop, with no frozen screenshot or empty definition panel obscuring the initial choices. Clicking an English word uses its captured bounds/context directly, keeps selection mode, immediately replaces the lookup/loading state and cancels the old request. Generation checks suppress late streams and completions. Blank and invalid-target clicks retain selection and the current definition. The definition panel is placed near the chosen target or a monitor corner with fewer recognized-word overlaps; panel actions continue to Retry/translation handlers. Explicit activation performs one new monitor capture and reapplies direct/selection routing. Esc cancels and closes the entire selection/definition lifetime. No click-time capture, change detection, validation or continuous OCR was added.

**Evidence:** Release build with zero warnings/errors; 33 lookup/input assertions (the original 18 plus 15 selection checks) pass using isolated providers, without identity/account access. They cover same-snapshot repeated selection, changed source remaining unchanged until explicit activation, refresh to direct/selection, non-English/blank targets, replacement/cancellation/late chunks, failure/Retry retention, full dismissal, balanced word/blank/refresh clicks and Esc input restoration. The first TDD selection slice failed because `SelectAsync` did not exist, then passed with the implementation.

A separate serialized `--selection-smoke` native WinUI/native-overlay run used a controlled desktop fixture, real `DesktopCapture` / Windows local OCR and an isolated definition provider. The visible fixture changed from detective to navigator: selecting the captured detective position retained detective and the original snapshot with capture count 1. Explicit activation recognized navigator with capture count 2 and excluded visible definition-overlay terms. Total monitor OCR timings were 119.5 ms initially and 90.0 ms on refresh. Native blank-click retention, dismiss-message closure and actual removal of both hooks/window passed. No game input was injected. The original same-family package registration was restored in `finally`; the shared secure connection was untouched. Native Escape routing is covered by the input checks; physical game Escape remains in 08.

Commands from the integration checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -SelectionSmoke
```

Ignored build-output reports are `agent-checks.txt` and `selection-smoke.txt` in `src/Lexnip.App/bin/Release/net10.0-windows10.0.19041.0/win-x64/`. Native diagnostics require a serialized slot and their package registration must be restored by the coordinator when run from a temporary worktree. The smoke uses no real account inference or consent.

**Deferred to ticket 08:** physical live dialogue visibility, multiple selections without advancing dialogue, blank-space interception, stale snapshot persistence during dialogue changes, explicit refresh both cursor routes, dense dialogue word accessibility around the definition panel, and physical Esc/input restoration in Disco Elysium. Ticket 05 closes only its authorized agent criteria; final game acceptance and the overall spec remain open.
