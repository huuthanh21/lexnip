# 05: Deliver selection mode using the last OCR snapshot

Status: ready-for-agent
Type: task
Blocked by: 04

**What to build:** Activating away from text enters selection mode, where the learner can click multiple words and receive definitions while the game keeps displaying normally.

## Agent acceptance criteria

Verify selection behavior using controlled text surfaces, input checks, and focused state/request tests. The physical Disco Elysium pass belongs to ticket 08 and does not block resolution of this implementation ticket.

- [ ] Reuse the activation's monitor OCR snapshot; clicking uses its word and context directly, without recapture, change detection, or validation.
- [ ] Intercept word and blank-space mouse clicks while selection mode is open so they cannot advance dialogue.
- [ ] Replace the definition immediately when another word is selected; late results cannot overwrite the latest selection.
- [ ] Ctrl + Forward explicitly refreshes OCR and applies the agreed cursor-over-word/direct versus cursor-away/selection routing again.
- [ ] Keep selection mode available after a definition or request failure; Esc closes selection and its definition overlay together.
- [ ] Verify with a changing controlled text surface that recognized positions remain unchanged until explicit refresh and that Lexnip's overlays do not contaminate refreshed OCR.

## Execution and completion

Agents implement and test selection-state transitions, manual refresh, input interception, and stale-response handling using the overlay/input approach verified in ticket 01. No automatic text-change checks may be introduced as a testing shortcut.

Resolve when the agent acceptance criteria pass. Record the final-game scenarios for ticket 08: live dialogue, repeated word selections without dialogue advancement, blank-space interception, snapshot persistence, explicit refresh, and Esc restoration. No routine human checkpoint is required.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized consolidating later game checks into ticket 08. This ticket closes on implementation and automated verification; final physical game acceptance remains outstanding in 08. See [execution strategy](../implementation-strategy.md).
