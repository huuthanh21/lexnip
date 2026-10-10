# 01: Prove the live game overlay and activation shortcut

Status: ready-for-agent
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable native overlay prototype over windowed/borderless Disco Elysium, activated with Ctrl + Forward, with sample word targets the user can select while the game stays visible and live.

## Acceptance criteria

- [ ] Start with WinUI 3 and verify clear transparency over the live game; evaluate a native Win32 overlay or WPF fallback only if needed.
- [ ] Ctrl + Forward opens/refreshes the prototype, consumes the matched button down/up, and leaves ordinary Forward behavior available when not used for activation.
- [ ] Selection clicks, including blank-space clicks, do not reach the game; Esc closes the overlay and restores game input.
- [ ] Verify positioning and hit testing at the user's display scaling; Quit removes the overlay and hooks.
- [ ] Keep the mouse hook responsive by dispatching other work outside it.
- [ ] Provide one-command run instructions and record the chosen overlay approach, evidence, and remaining game compatibility limits. Setup belongs to the prototype, not a separate tooling ticket.

## Execution and human checkpoint

Agents build and check the overlay/input prototype and provide a short runnable verification flow. The user opens Disco Elysium in windowed/borderless mode and validates clear live transparency, physical Ctrl + Forward behavior, click interception, display scaling, and restored game input. Desktop/synthetic checks alone do not establish game compatibility.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md), save reproducible run instructions and actual game evidence, and resolve this gate only after its human checks pass. Keep the selected overlay approach available to later implementers on the integration branch.
