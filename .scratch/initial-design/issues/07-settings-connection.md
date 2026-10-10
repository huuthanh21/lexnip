# 07: Configure the shortcut and manage the ChatGPT connection

Status: ready-for-agent
Type: task
Blocked by: 04

**What to build:** A tray-launched settings workflow that changes the activation shortcut, displays the current ChatGPT connection, and allows the user to reconnect or sign out.

## Agent acceptance criteria

Verify settings, bindings, credential lifecycle, and tray behavior through focused automated and local smoke checks. Physical game rebinding and final browser reconnection belong to ticket 08.

- [ ] Launch manually into the system tray with settings and Quit; do not enable automatic startup.
- [ ] Default to Ctrl + mouse Forward and allow rebinding; applying a new binding updates activation behavior and stops consuming the previous binding.
- [ ] Preserve shortcut settings across launches without storing lookup history or screenshots.
- [ ] Display connection state and support sign-in/reconnection/sign-out; protect any retained credentials in local secure storage and keep credentials out of logs.
- [ ] Signing out clears the connection; requests fail visibly until the user reconnects, with no automatic change to a separately billed provider.
- [ ] Quit removes overlays and hooks and prevents pending requests from reopening UI.

## Execution and completion

Agents implement settings, tray lifecycle, local credential protection, and binding updates. Use simulated account states and isolated credential-store test data to verify sign-out/reconnection without clearing the user's working grant from ticket 03. Validate binding changes with controlled input; final physical game behavior is checked in ticket 08. Do not add automatic startup.

Resolve when the agent acceptance criteria pass. Record the final-game binding, settings persistence, Quit, and real sign-out/reconnect scenarios for ticket 08. No routine human checkpoint is required; fresh consent needed to restore a failed working connection remains an explicit exception.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized autonomous implementation after the feasibility phase. Routine physical binding and final reconnection checks move to ticket 08; tests must preserve the working grant established in ticket 03. See [execution strategy](../implementation-strategy.md).
