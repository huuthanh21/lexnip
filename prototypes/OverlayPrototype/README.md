# Tickets 01–02: live overlay and monitor OCR prototype

This retained native feasibility prototype preserves ticket 01's verified overlay/input mode and adds ticket 02's local OCR/context mode. Both tickets are resolved after agent checks and the user's actual game acceptance. It makes no AI requests. The integrated V1 app is now complete and accepted; start with the [root README](../../README.md) to run it. The prototype's default mode still uses three fixed sample targets; use `-Ocr` for recognized game words.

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

Diagnostics are beside the executable in `bin/Release/net10.0-windows10.0.19041.0/win-x64/`: `prototype-diagnostics.log`, `agent-checks.txt`, `ocr-checks.txt`, and `winui-probe.txt`. The launcher/script displays the exact path. They record prototype actions, coordinates, DPI, counts, timing and cleanup. No credentials, screenshots, or recognized game text are stored. This development-output location avoids inherited parent-package AppData virtualization observed during agent launches. Logs/build output are excluded from Git.

## Overlay approach and limits

Started with WinUI 3, Windows App SDK 1.8.260921001. On this machine, ordinary transparent XAML content remained black instead of revealing a changing underlying window. This tests the basic documented configuration, not every community compositor workaround. The chosen approach keeps WinUI 3 for the launcher and uses a native Win32 layered, color-keyed, topmost, nonactivating window for the selection display. No WPF fallback was necessary.

Fully transparent/color-keyed pixels normally let mouse input through ([Microsoft window features](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)). A dedicated message-loop thread installs `WH_MOUSE_LL`/`WH_KEYBOARD_LL`, intercepts selection button pairs even in clear space, and posts activation/selection/dismissal messages. Drawing, logging, and other work happen outside the hook callbacks ([Microsoft mouse hook documentation](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc)). Coordinates stay in physical virtual-screen pixels; target sizes derive from `GetDpiForWindow` after positioning on the selected monitor.

The user confirmed all six supplied ticket 01 physical-game checklist items passed on October 11, 2026. The visible panels and sample targets are intentionally near the top-left; the transparent input window spans the entire cursor monitor. Exact game mode, scaling value, and optional additional-monitor coverage were not separately reported for that pass; compatibility is established for the tested setup. Exclusive fullscreen is outside scope. Run the game and prototype at the same ordinary user privilege level. No elevation or game injection is implemented. Ticket 02's actual OCR/capture acceptance is recorded below; ChatGPT, settings, tray lifecycle, and final deployment remain later tickets.

## Physical game checklist

1. Open Disco Elysium in windowed or borderless mode at your usual scaling. Launch the prototype, minimize its launcher, and switch back to the game. Note ordinary Forward behavior before activation.
2. Ctrl + Forward opens the overlay on the cursor's monitor. Release Ctrl **before** releasing Forward once. The game stays visibly live and clear behind the panels, with no pause, tint, or frozen screenshot.
3. Click the centers and edges of **volition**, **inland**, and **empire**, then blank space over a dialogue control. Labels/hits line up; selected-word feedback is correct; none of these clicks advances dialogue. Moving the cursor still works.
4. Ctrl + Forward again increments the snapshot and moves sample targets. Ordinary selection clicks do not refresh it. Repeat on another monitor if you use one.
5. Esc removes the overlay and restores normal game clicks and ordinary Forward behavior. Repeat several activation/dismissal cycles, including holding a selection click while pressing Esc.
6. Activate again and click **Quit prototype**. Overlays disappear, the process exits, and game input still works. Report results by checklist number, plus display scaling and game mode; failures need only the affected steps rechecked after a fix.

Ticket 01 is resolved after the user's attended checklist pass. Agent evidence and the physical confirmation are recorded in [ticket 01](../../.scratch/initial-design/issues/01-live-game-overlay.md).

## Ticket 02: launch and game acceptance

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\overlay.ps1 -Ocr
```

The development identity is already registered on this PC. The build bundles .NET and Windows App SDK runtimes. English `en-US` Windows OCR is installed; its reported maximum image dimension is 10,000. Missing identity or English support produces an actionable prerequisite message.

Minimize the launcher and return to the game. Ctrl + Forward shows loading, captures the cursor monitor once, briefly hides Lexnip's visible UI for clean capture, then restores the live overlay while OCR finishes. Green outlines now appear at **actual recognized word positions**, rather than ticket 01's fixed top-left samples. The header remains at the top-left, and a captured-context panel appears at the bottom-left. A cursor hit selects that word immediately; otherwise click an outlined word. The selected word, sentence/block and capture/OCR/total timings appear in the panel and launcher. Long text may overflow the small overlay panel; press Esc and restore the scrollable launcher to read it fully.

Clicking does not recapture. Ctrl + Forward explicitly refreshes; Esc dismisses and prevents late results from reopening the display. Quit restores input and removes hooks. This is an OCR inspection prototype: the full selection surface stays available even when activation hits a word. Direct-definition presentation belongs to later tickets.

Word coordinates stay in physical monitor pixels, with proportional image resizing only when needed. Text blocks use adjacent-line geometry and punctuation, with separation at large gaps, columns and numbered responses. Unclear ending punctuation falls back to the captured block. The user accepted this heuristic in the tested game scenes; other layouts, speaker labels and response choices may still need refinement. Only captured visible text is used; no missing off-screen sentence completion is added. Rotation beyond two degrees reports an error instead of inaccurate hit boxes.

Captures and recognized source text remain in memory. No screenshot/lookup history or network requests are added. Own-window exclusion combines [Windows display affinity](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) with short hide/restore and compositor synchronization. [Windows OCR requires desktop package identity](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr); [sparse identity packaging](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/grant-identity-to-nonpackaged-apps) keeps binaries in the development folder. The package is registered per user. The dedicated `CN=Lexnip Development` public certificate was trusted in LocalMachine/TrustedPeople through the user-approved UAC prompt; its non-exportable signing key stays in CurrentUser/My. A fresh PC needs explicit certificate trust before signed MSIX installation; `scripts/identity.ps1 -TrustCertificate` performs that narrow trust step from an elevated PowerShell after the registration script has generated the certificate. No certificate/key/package output is committed.

Reproduce agent checks with another prototype closed:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\overlay.ps1 -OcrChecks
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\overlay.ps1 -AgentChecks -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\overlay.ps1 -Ocr -Smoke -NoBuild
```

Agent preparation passed 35 OCR assertions, the 33 original overlay/input assertions, and an actual packaged WinUI shell check that excludes the visible launcher and overlay from capture and quits with capture pending. A 2560×1440/96-DPI own-process text fixture measured 136.5 ms initial total and 102.5 ms refresh total; visible-launcher shell capture measured 187.8 ms. Synthetic fixtures are in source; no game screenshot fixtures have been retained.

On October 11, 2026, the user completed the following game checklist and reported “Done. I think it works pretty well.” Actual game diagnostics recorded ten activations at 2560×1440/96 DPI: capture-plus-OCR total was 230.7–298.4 ms, averaging 247.0 ms, with one capture per activation and successful hook/window cleanup on Quit. Recognition and captured context were qualitatively accepted; no detailed error rate was recorded. Exact game mode and optional additional-monitor coverage were not separately reported.

1. Open a dialogue paragraph in windowed/borderless Disco Elysium at your usual scaling. Activate away from text. Check live game visibility and green boxes at actual words, including line ends.
2. Click three words across wrapped lines, including centers/edges. Check target, sentence and nearby paragraph against visible source, with no unrelated UI/response text or dialogue advance. Use the launcher for long text.
3. Try a second scene with multiple sentences and, if available, unclear punctuation/a visible fragment. Check sentence boundaries and block fallback; report recognition/context errors. No off-screen text should appear.
4. Refresh while Lexnip is visible. No Lexnip header/context/launcher words should become targets. Word/blank clicks retain the snapshot. Esc permits advancing dialogue; the next activation reflects the changed source.
5. Note capture/OCR/total timings for three activations, game mode and scaling; repeat on another monitor if normally used. The total target is one second, subject to measured game results.
6. Esc during loading, then test Quit. Input returns and no late overlay reopens.

[Ticket 02](../../.scratch/initial-design/issues/02-monitor-ocr-context.md) is resolved after the user's game acceptance. The ticket records the agent checks, physical confirmation and all ten measured game activations. Tickets 03–08 were subsequently implemented, verified and resolved; their evidence remains in the tracker.
