# 02: Prove monitor OCR and reconstruct lookup context

Status: ready-for-agent
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable local prototype that captures the cursor's monitor on explicit activation, identifies a selected English word, and displays its captured sentence and nearby dialogue block without calling an AI provider.

## Acceptance criteria

- [ ] Establish package identity and check English Windows OCR support and supported image dimensions; report missing prerequisites clearly.
- [ ] Capture/OCR once per explicit activation; do not freeze the displayed screen or add polling, click-time capture, or change detection.
- [ ] Map recognized word positions correctly across display scaling and monitor coordinates, including any image resizing required by OCR limits.
- [ ] Reconstruct the nearby text block and containing sentence from actual Disco Elysium dialogue; use the block when punctuation is unclear and never invent off-screen text.
- [ ] Keep captures local and exclude the prototype's own UI from capture.
- [ ] Measure OCR time against the one-second target and record recognition/context results from game dialogue.

## Execution and human checkpoint

Agents implement capture/OCR, exercise reconstruction and coordinate mapping with local fixtures, and instrument latency. The user supplies a real game session for checking actual dialogue recognition and game capture. Game captures used as explicit test fixtures remain local; this does not add production screenshot or lookup-history persistence.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md), record real game recognition/context and timing evidence, and resolve this gate only after its human checks pass. Preserve reusable capture/OCR code and explicitly approved local fixtures for later automated verification.
