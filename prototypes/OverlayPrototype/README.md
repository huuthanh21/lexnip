# Ticket 01: live overlay/input prototype

This feasibility prototype tests whether a live, clear overlay and Ctrl + Forward input interception work over windowed/borderless Disco Elysium. It uses three sample single-word targets, **not game OCR or AI definitions**. It is not the v1 app. Only ticket 01 is implemented.

## Run

From `C:\Repos\lexnip`, in PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1
```

The script installs .NET SDK 10.0.401 in `%LOCALAPPDATA%\Lexnip\tooling\dotnet` if absent, restores NuGet dependencies, builds Release, and launches. No administrator, Visual Studio, global PATH change, or MSIX deployment is required for this gate. The Windows App SDK runtime is bundled with the build; the SDK install includes the .NET Desktop runtime. The application runs as the current user. Only one instance may run at a time.

Minimize the WinUI launcher and switch to the game. Ctrl + mouse Forward (Button 5/XBUTTON2) opens sample targets on the cursor's monitor. Click targets or blank space. Another activation increments the displayed snapshot number and alternates target positions. Esc closes selection. Quit works in both the launcher and the overlay. Clicking uses the existing sample positions until explicit refresh; no screenshot is displayed or saved.

The prototype reserves clicks only on the active monitor; mouse movement remains available, and the game keeps foreground focus. A click that began before activation retains its matching passed release. Consumed button releases remain consumed after Ctrl release, Esc, or monitor crossing. Selection is dispatched after the intercepted left-button release, so Quit does not remove hooks halfway through its own click.

## Agent checks

Close a running prototype before using any diagnostic mode:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -Smoke -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -WinUIProbe -NoBuild
```

`-AgentChecks` validates input routing and native lifecycle against an own-process live-color desktop fixture. It briefly draws that fixture, checks composed pixels, physical monitor bounds, foreground preservation, word hits, refresh, dismissal, and real hook removal. It does not inject mouse/keyboard input into the game or other applications. Scaling checks at 100/125/150/200% and negative monitor origins exercise coordinate boundaries in isolation; actual desktop checks are at the host's configured scaling.

`-Smoke` launches the actual WinUI shell, installs hooks, and closes through the normal lifecycle. `-WinUIProbe` starts a borderless WinUI window with ordinary transparent XAML content over a changing own-process fixture and records whether blank areas reveal it live; a false transparency result is a feasibility finding rather than a tool failure.

Diagnostics are local in `%LOCALAPPDATA%\Lexnip\prototype\overlay.log`, with summary files `agent-checks.txt` and `winui-probe.txt`. They record only prototype actions, coordinates, DPI, routing counts, callback timing, and cleanup. No credentials, screenshots, or game text are stored. Raw logs and generated build output are excluded from Git.

## Overlay approach and limits

Started with WinUI 3, Windows App SDK 1.8.260921001. On this machine, ordinary transparent XAML content remained black instead of revealing a changing underlying window. This tests the basic documented configuration, not every community compositor workaround. The chosen approach keeps WinUI 3 for the launcher and uses a native Win32 layered, color-keyed, topmost, nonactivating window for the selection display. No WPF fallback was necessary.

Fully transparent/color-keyed pixels normally let mouse input through ([Microsoft window features](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)). A dedicated message-loop thread installs `WH_MOUSE_LL`/`WH_KEYBOARD_LL`, intercepts selection button pairs even in clear space, and posts activation/selection/dismissal messages. Drawing, logging, and other work happen outside the hook callbacks ([Microsoft mouse hook documentation](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc)). Coordinates stay in physical virtual-screen pixels; target sizes derive from `GetDpiForWindow` after positioning on the selected monitor.

The user confirmed all six supplied physical-game checklist items passed on October 11, 2026. The visible panels and sample targets are intentionally near the top-left; the transparent input window spans the entire cursor monitor. Exact game mode, scaling value, and optional additional-monitor coverage were not separately reported; compatibility is established for the tested setup. Exclusive fullscreen is outside scope. Run the game and prototype at the same ordinary user privilege level. No elevation or game injection is implemented. Actual OCR, capture exclusion, ChatGPT, settings, tray lifecycle, and deployment remain their own tickets.

## Physical game checklist

1. Open Disco Elysium in windowed or borderless mode at your usual scaling. Launch the prototype, minimize its launcher, and switch back to the game. Note ordinary Forward behavior before activation.
2. Ctrl + Forward opens the overlay on the cursor's monitor. Release Ctrl **before** releasing Forward once. The game stays visibly live and clear behind the panels, with no pause, tint, or frozen screenshot.
3. Click the centers and edges of **volition**, **inland**, and **empire**, then blank space over a dialogue control. Labels/hits line up; selected-word feedback is correct; none of these clicks advances dialogue. Moving the cursor still works.
4. Ctrl + Forward again increments the snapshot and moves sample targets. Ordinary selection clicks do not refresh it. Repeat on another monitor if you use one.
5. Esc removes the overlay and restores normal game clicks and ordinary Forward behavior. Repeat several activation/dismissal cycles, including holding a selection click while pressing Esc.
6. Activate again and click **Quit prototype**. Overlays disappear, the process exits, and game input still works. Report results by checklist number, plus display scaling and game mode; failures need only the affected steps rechecked after a fix.

Ticket 01 is resolved after the user's attended checklist pass. Agent evidence and the physical confirmation are recorded in [ticket 01](../../.scratch/initial-design/issues/01-live-game-overlay.md). No other ticket has started.
