# Lexnip integrated app

WinUI 3 shell, native layered Win32 overlay/input, local monitor OCR, and the same dedicated official ChatGPT connection established in tickets 01–03. The tested `Native`, `MonitorOcr` and `OcrSnapshot` source files are linked from the preserved prototype. The integrated assembly retains `OverlayPrototype.exe`, the sparse package's application identity and the shared singleton mutex.

From the integration checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -Smoke
```

`-NoBuild` reuses the Release output. Agent checks do not install or relocate package identity and use isolated controlled capture/provider boundaries; they do not consume account requests. Smoke launches the integrated WinUI app, briefly displays its own synthetic desktop text, captures/OCRs that monitor once, and completes one real strict-schema definition with the saved plan account. It synthesizes no game input and does not establish physical game acceptance. No sign-in, sign-out, forced renewal, translation or model-selection mutation runs automatically.

The app uses GPT-6-Luna / none for contextual definitions. Only the target and its nearby captured paragraph are sent. The source sentence always comes from the OCR snapshot. A provisional streaming meaning appears first; typed metadata appears only after completed validation. The UI formats the CEFR level alone independently of the connection prototype's display formatter.

The shared encrypted account now lives at `%USERPROFILE%\.lexnip\connection`, protected with DPAPI and an owner-only ACL. Ticket 04 uncovered inherited host-app AppData virtualization. The connection module migrates only its own dedicated legacy Lexnip store, retains the encrypted legacy file for rollback, and never overwrites an existing stable connection. The coordinator verified the original host/client, plan permission and model choice in memory; the integrated packaged process reused that same migrated connection without consent.

October 11, 2026 verification: Release built with zero warnings/errors; 18 focused controller/input assertions passed. The real integrated smoke captured/OCRed once in 136.4 ms (capture 92.7 ms, OCR 35.5 ms), displayed first meaning at 2865.7 ms from activation, and completed/rendered at 5025.8 ms. This single controlled-text run met the OCR/first-text targets; the feasibility record retains earlier missed targets and variable provider latency. Outside-click dismissal, visible shell restoration, own-UI exclusion and native hook/window cleanup passed. Final physical game acceptance is pending under 08.

Diagnostics and check reports live in the ignored build directory: `lexnip-diagnostics.log`, `agent-checks.txt`, and `integrated-smoke.txt`. Production diagnostics record counters, timing, model and safe failure category/code, without captures, source text, answers, credentials, or account identity. No lookup history is saved.

`identity.ps1` retains `Lexnip.Prototype` 0.2.0.0 and the existing signing identity. Windows cannot update a sparse external location in place, so deliberately selecting a different build reinstalls the same signed family/application identity and rolls back to the recorded previous location if installation fails. It never removes build files or the independent encrypted connection. Serialise native smoke runs and identity relocation across worktrees.

`LookupController` is the public behavior boundary for one-shot activation, request lifetime, streamed state, failures, Retry and dismissal. `LookupState` is immutable and supports partial properties. The partial controller/overlay/shell hooks permit selection, translation and settings adapters to live in separate files. Native hook callbacks only route input/post messages; OCR/network tasks execute outside the input thread. Native overlay updates use queued immutable state, never a reverse synchronous callback while the controller lock is held.

Esc or a left outside click closes a direct overlay. Replacing/closing its lifetime cancels work and rejects late capture, chunks and completion. Quit removes both native hooks and the overlay. Remaining physical game compatibility and final acceptance belong to ticket 08.

Ticket 07 adds a native notification-area icon. Manual launch keeps Settings hidden; double-click the icon or choose Settings from its right-click menu. Closing Settings hides it; choose Quit to cancel requests and remove hooks, overlays and the icon. Automatic startup remains deferred. Shortcut settings persist independently of account credentials at `%USERPROFILE%\.lexnip\settings.json`. Apply writes the chosen mouse button/exact modifier chord and immediately updates native input routing. Unmodified Left/Right are rejected to preserve ordinary clicking.

Settings displays the active ChatGPT account and its usable grant. Sign in/Reconnect opens official browser consent using the existing dedicated application registration. Sign out dismisses pending lookup UI and clears all access, refresh and ID tokens/scopes from the encrypted active document, retaining host/client/subject identity and chosen model for returning consent. This is a local disconnection; requests fail with reconnect guidance until consent is completed again. There is no provider fallback. Quit also cancels pending browser callbacks so they cannot restore credentials or UI afterward.

`--settings-smoke` runs native tray/window lifecycle checks without captures, browser consent, inference or sign-out; reports go to ignored `settings-smoke.txt`. Focused agent checks use a unique temporary DPAPI directory and synthetic HTTP, never the working user grant. Final physical game rebinding, fresh process persistence and real sign-out/browser reconnection remain ticket 08 scenarios.
