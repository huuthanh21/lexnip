# 05: Activate the replacement OCR in Lexnip with strictly on-demand resources

Status: ready-for-agent
Type: task
Blocked by: 03, 04
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** activating Lexnip runs the replacement CPU pipeline, reveals the existing direct lookup or selection overlay from a frozen screenshot, and keeps OCR resources inactive between explicit requests.

**Blocking tickets:** [03: Make difficult English words accurately selectable](03-precise-word-selection.md), [04: Give each lookup coherent paragraph context](04-paragraph-context.md)

## Acceptance criteria

- [ ] Replace the production Windows OCR route with the replacement snapshot path while preserving the existing lookup controller, provider contracts, own-window exclusion, original screenshot glyphs and overlay reveal/highlight behavior.
- [ ] App startup, idle tray/Settings use and time between activations perform no OCR capture, model preload, session construction, inference or OCR GPU initialization. Production activation does not depend on the Windows English OCR language pack.
- [ ] Scope inference resources to each explicit OCR operation; release them after success, error or safe cancellation. Keep only the active screenshot/snapshot for selection and release those on dismissal/replacement. Do not retain results or sessions for later activations.
- [ ] Hover, word selection, definition Retry with valid context and sentence translation reuse the snapshot without capture or inference. Explicit activation/refresh obtains one new screenshot; capture/OCR Retry remains an explicit attempt.
- [ ] Dismissal, rapid replacement and Quit cancel obsolete work, suppress late publication, perform safe cleanup before releasing serialization, and start no further stage after cancellation.
- [ ] Existing failure/Retry guidance and empty-result behavior work with the new pipeline. Add no OCR UI copy, controls, model settings or account interactions.
- [ ] Native activation/rendering and controller lifecycle checks verify end-to-end behavior, complemented by real resource observations after completion/cancellation. Record cold-start latency without introducing idle optimizations.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

