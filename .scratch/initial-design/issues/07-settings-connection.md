# 07: Configure the shortcut and manage the ChatGPT connection

Status: claimed
Type: task
Blocked by: 04

**What to build:** A tray-launched settings workflow that changes the activation shortcut, displays the current ChatGPT connection, and allows the user to reconnect or sign out.

## Agent acceptance criteria

Verify settings, bindings, credential lifecycle, and tray behavior through focused automated and local smoke checks. Physical game rebinding and final browser reconnection belong to ticket 08.

- [x] Launch manually into the system tray with settings and Quit; do not enable automatic startup.
- [x] Default to Ctrl + mouse Forward and allow rebinding; applying a new binding updates activation behavior and stops consuming the previous binding.
- [x] Preserve shortcut settings across launches without storing lookup history or screenshots.
- [x] Display connection state and support sign-in/reconnection/sign-out; protect any retained credentials in local secure storage and keep credentials out of logs.
- [x] Signing out clears the connection; requests fail visibly until the user reconnects, with no automatic change to a separately billed provider.
- [ ] Quit removes overlays and hooks and prevents pending requests from reopening UI.

## Execution and completion

Agents implement settings, tray lifecycle, local credential protection, and binding updates. Use simulated account states and isolated credential-store test data to verify sign-out/reconnection without clearing the user's working grant from ticket 03. Validate binding changes with controlled input; final physical game behavior is checked in ticket 08. Do not add automatic startup.

Resolve when the agent acceptance criteria pass. Record the final-game binding, settings persistence, Quit, and real sign-out/reconnect scenarios for ticket 08. No routine human checkpoint is required; fresh consent needed to restore a failed working connection remains an explicit exception.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized autonomous implementation after the feasibility phase. Routine physical binding and final reconnection checks move to ticket 08; tests must preserve the working grant established in ticket 03. See [execution strategy](../implementation-strategy.md).


## Agent verification in progress

Release build passed with zero warnings/errors. After merging selection ticket 05, 46 lookup/input assertions passed, including 13 settings/isolated connection assertions. They verify default/persistent bindings, exact modifier matching, immediate replacement of the old activation chord, retained consumed release after rebinding, rejection of unmodified primary clicks, isolated DPAPI sign-out, failure before network after sign-out, reuse of the same client/host/model with fresh consent and no retained token hints, and restored synthetic credentials in a fresh connection instance.

The native `--settings-smoke` check passed hidden manual startup with an actual Shell_NotifyIcon tray icon, tray callback opening Settings, native WM_CLOSE hiding Settings followed by reopening, and explicit Quit removing the icon, tray HWND, overlay HWND and hooks. The working grant remained intact; this smoke performed no browser consent, capture, inference or sign-out. Programmatic Window.Close bypasses AppWindow.Closing; the smoke uses the same native close message as the user's window close control.

The coordinator is adding the terminal controller disposal guard so an activation already queued by the native hook cannot start a request after Quit. The final Quit criterion remains unchecked until that guard and its behavior check are merged and verified here.
