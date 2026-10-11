# 06: Deliver on-demand Vietnamese sentence translation

Status: resolved
Type: task
Blocked by: 04

**What to build:** A Translate sentence button beside the English definition translates the captured source sentence into Vietnamese in the same overlay.

## Agent acceptance criteria

Verify translation and the shared overlay with automated integration checks. Actual game use in both lookup modes belongs to ticket 08.

- [x] Translate the original English sentence containing the lookup target, using the captured dialogue block when punctuation is unclear.
- [x] Issue no translation request until the button is clicked; keep the English definition and source text visible.
- [x] Display translation loading, the Vietnamese result, and useful failure/Retry behavior without replacing the English definition.
- [x] Bind translation requests to the lookup/overlay lifetime: switching words or closing the overlay prevents late translation results from appearing.
- [x] Verify translation against the shared overlay contract, including lookup replacement and closure. Complete an automated direct-lookup check; selection-mode game integration is checked in ticket 08 once ticket 05 is present, so 05 does not block this ticket.

## Execution and completion

Agents implement and test on-demand translation and request lifetime against the shared overlay. Use supplied source text and the secure connection established in ticket 03 for real inference checks while the grant remains valid; use simulated failures for repeatable error and request-lifetime tests.

Resolve when the agent acceptance criteria pass and record the direct/selection game scenarios for ticket 08. No routine user intervention is required for each inference request. If fresh account consent becomes necessary, prepare a specific handoff and continue independent unblocked work.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized autonomous implementation after the feasibility phase. Game translation checks move to ticket 08; the existing independence from ticket 05 is preserved. See [execution strategy](../implementation-strategy.md).
- October 11, 2026: Implemented on-demand Vietnamese translation using the captured sentence, with dialogue-block fallback for unclear punctuation. Translation loading, result, failure and independent Retry preserve the English definition and source. Lookup replacement and closure cancel in-flight translation and suppress late results. Offline checks cover these contracts and the ambiguous-punctuation fallback.
- October 11, 2026: `scripts/lexnip.ps1 -AgentChecks` passed 59 lookup/input assertions after integrating selection, connection settings, lifecycle guards, and translation. `scripts/translation-native-smoke.ps1` completed a direct shared-overlay check with a synthetic 336-character single sentence and real `gpt-6.1-sol/low` inference in 7,884.5 ms. The source/definition measured 300 px within 636 px available; the Vietnamese text measured 200 px within 208 px available in a 560×960 px panel. The check confirmed the source and definition remained visible with the result and that the controls stayed within the open panel. A first layout attempt measured only 92 px for the Vietnamese result; expanding the translation region corrected that failure. Real inference latency varies. No inference runs as part of the default offline suite.
- October 11, 2026: Resolved against the automated offline and direct-overlay checks. Physical in-game translation in direct and selection modes remains for ticket 08; this smoke did not register package identity or exercise game input.

## Answer

Implemented a separate clicked Vietnamese sentence request using verified `gpt-6.1-sol` / `low`, the original captured sentence, and captured-block fallback when punctuation is unclear. Loading/result/failure/Retry retain English definition and source. Replacement, closure and Quit cancel translation and reject late results. Default agent checks use isolated providers and send no real requests.

Initial delivery passed 59 combined assertions and a real long-sentence direct native overlay smoke. Integrated ticket 08 preparation added selection-mode translation and simultaneous definition/translation failure checks, fixed cancelled translation loading on definition Retry and overlapping Retry targets, and made long English/Vietnamese content independently scrollable. The final 76-assertion suite and independently reviewed build `b2b703b` pass. The signed bundle completed real definitions and clicked translations in both modes with exactly two captures, unchanged English/source, preserved grant/application identity and actual Quit cleanup. Final clicked translation timings were 5408.6 ms direct and 4166.0 ms selection; no latency guarantee is claimed.

Agent acceptance is resolved. Physical in-game translation, actual displays/input and sign-out/browser reconnection remain unchecked under [ticket 08](08-ship-verify-v1.md) and its [final checklist](../final-acceptance.md).
