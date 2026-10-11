# 07: Configure the shortcut and manage the ChatGPT connection

Status: resolved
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
- [x] Quit removes overlays and hooks and prevents pending requests from reopening UI.

## Execution and completion

Agents implement settings, tray lifecycle, local credential protection, and binding updates. Use simulated account states and isolated credential-store test data to verify sign-out/reconnection without clearing the user's working grant from ticket 03. Validate binding changes with controlled input; final physical game behavior is checked in ticket 08. Do not add automatic startup.

Resolve when the agent acceptance criteria pass. Record the final-game binding, settings persistence, Quit, and real sign-out/reconnect scenarios for ticket 08. No routine human checkpoint is required; fresh consent needed to restore a failed working connection remains an explicit exception.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized autonomous implementation after the feasibility phase. Routine physical binding and final reconnection checks move to ticket 08; tests must preserve the working grant established in ticket 03. See [execution strategy](../implementation-strategy.md).


## Answer

Implemented a manually launched native system-tray workflow with Settings and Quit. Settings opens through the native tray callback/menu, closes to the tray, and scrolls at larger display scaling. No automatic startup is added. The default is Ctrl + Forward; Apply validates and persists exact mouse/modifier bindings to `%USERPROFILE%\.lexnip\settings.json` and immediately publishes them to the input thread. Unmodified Middle/Back/Forward are available; Left/Right require a modifier. Matched activation releases remain consumed even when the binding changes while held.

Settings displays the active ChatGPT account or a disconnected state, plus official Sign in/Reconnect and Sign out. The same dedicated application/host/client is retained. Local sign-out dismisses the current lookup, cancels pending sign-in, clears access/refresh/ID tokens and granted scopes from the protected DPAPI document, and removes pending registration data. Host/client/subject registration and the chosen model remain encrypted for returning consent. Signed-out requests fail visibly before network activity; there is no provider fallback. Quit cancels settings work and disposes the controller, overlay/hooks, connection and tray. The terminal controller disposal guard prevents a queued activation or Retry from opening a new lifetime after Quit.

**Verification:** Release build passed with zero warnings/errors. After merging the current integration branch, `scripts/lexnip.ps1 -AgentChecks` passed **47 lookup/input assertions**, including 13 settings/isolated-connection assertions and the terminal queued-activation/Retry check. The settings checks cover default/persisted bindings, exact modifier matching, replacement of the old chord, retained consumed release after rebinding, safe primary-click validation, isolated DPAPI sign-out, network-free failure after sign-out, returning client/host/model identity with fresh consent and no token hint, and restored synthetic credentials in a fresh connection instance. Synthetic HTTP and a unique temporary credential directory were used; the working user grant was never signed out.

The native `--settings-smoke` check passed hidden manual startup with an actual Shell_NotifyIcon tray icon, tray callback opening Settings, native WM_CLOSE hiding Settings followed by reopening, and explicit Quit removing the icon, tray HWND, overlay HWND and hooks. It performed no browser consent, capture, inference or sign-out. Programmatic Window.Close bypasses AppWindow.Closing; the smoke uses the same native close message as the user's close control. Ignored reports are `agent-checks.txt` and `settings-smoke.txt` in the Release output directory.

**Ticket 08 handoff:** Test physical rebinding in Disco Elysium (including ordinary old-button input and a held-button release), settings persistence across two actual process launches, tray Settings/close/reopen, Quit during a pending request with restored game input, and real sign-out then official browser reconnection last. Isolated reconnection here is a simulated consent/grant restoration; it does not claim the final browser scenario passed. Ticket 08 and the overall spec remain unresolved.
