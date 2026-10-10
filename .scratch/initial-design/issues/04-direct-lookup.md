# 04: Deliver direct lookup from game text to English definition

Status: ready-for-agent
Type: task
Blocked by: 01, 02, 03

**What to build:** A manually launched app where Ctrl + Forward over an English word in Disco Elysium runs local monitor OCR and opens that word's contextual English definition overlay.

## Agent acceptance criteria

Verify the implementation with automated integration checks, controlled source text, and the platform/account approach proven by tickets 01–03. The complete workflow's physical game verification belongs to ticket 08; it is not a prerequisite for resolving this implementation ticket.

- [ ] Integrate the validated overlay, capture/context, and ChatGPT connection approaches, preserving the configurable-shortcut design even before the settings UI is added.
- [ ] Perform one monitor OCR pass per activation and route cursor-over-word activation directly to one definition overlay, without entering selection mode.
- [ ] Send only the selected word and nearby recognized text; display the word, part of speech, English definition, and captured source sentence.
- [ ] Show loading immediately, use the validated model, and instrument complete activation-to-first-text latency. Measure the integrated path with controlled text; ticket 08 records actual game measurements.
- [ ] Esc or an outside click dismisses a direct overlay; closing or replacing it prevents any late result from reopening or overwriting it.
- [ ] Display connection/provider failures with Retry and impose no Lexnip daily quota.

## Execution and completion

Agents implement the complete direct-lookup path, including request lifetime and failures. Use a controlled desktop text surface for an integrated smoke check and focused tests for capture-to-word-to-request routing, request cancellation, and failures. Reuse the verified native platform and secure account connection; an automated smoke check does not establish final game compatibility.

Resolve when the agent acceptance criteria pass, recording runnable instructions, verification evidence, and the direct-lookup game scenarios deferred to ticket 08. No routine human checkpoint is required. A failed feasibility assumption or fresh account consent requirement must be recorded and surfaced rather than bypassed.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized an attended 01–03 phase followed by autonomous implementation. Physical direct-lookup acceptance moves to ticket 08; product behavior and blockers remain unchanged. See [execution strategy](../implementation-strategy.md).
