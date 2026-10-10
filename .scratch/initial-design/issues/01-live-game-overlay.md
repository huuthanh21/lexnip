# 01: Prove the live game overlay and activation shortcut

Status: ready-for-human
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable native overlay prototype over windowed/borderless Disco Elysium, activated with Ctrl + Forward, with sample word targets the user can select while the game stays visible and live.

## Acceptance criteria

- [ ] Start with WinUI 3 and verify clear transparency over the live game; evaluate a native Win32 overlay or WPF fallback only if needed.
- [ ] Ctrl + Forward opens/refreshes the prototype, consumes the matched button down/up, and leaves ordinary Forward behavior available when not used for activation.
- [ ] Selection clicks, including blank-space clicks, do not reach the game; Esc closes the overlay and restores game input.
- [ ] Verify positioning and hit testing at the user's display scaling; Quit removes the overlay and hooks.
- [x] Keep the mouse hook responsive by dispatching other work outside it.
- [ ] Provide one-command run instructions and record the chosen overlay approach, evidence, and remaining game compatibility limits. Setup belongs to the prototype, not a separate tooling ticket.

## Execution and human checkpoint

Agents build and check the overlay/input prototype and provide a short runnable verification flow. The user opens Disco Elysium in windowed/borderless mode and validates clear live transparency, physical Ctrl + Forward behavior, click interception, display scaling, and restored game input. Desktop/synthetic checks alone do not establish game compatibility.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Agent evidence — October 11, 2026

**State:** Runnable and agent-checked; awaiting the user's actual Disco Elysium pass. This is not a resolved gate. Tickets 02–08 were not implemented or started.

- Git baseline: `98a3c1c` on `main`; working prototype lives on `integration/initial-design`. The checkout previously had no Git repository or .NET SDK. Commits use the explicit agent identity `Lexnip Agent <lexnip-agent@localhost>` because no user Git identity was configured; global Git configuration was not changed.
- Installed .NET SDK 10.0.401 locally at `%LOCALAPPDATA%\Lexnip\tooling\dotnet`. NuGet supplies Windows SDK references and the self-contained Windows App SDK 1.8.260921001 runtime. No administrator, global PATH change, or Visual Studio installation was needed. Unpackaged development is sufficient for ticket 01; OCR/package identity remains ticket 02's gate. SDK and generated output stay outside Git.
- Started with a runnable WinUI 3 transparency probe. On the actual 2560×1440 desktop, DPI 96 (100%), its ordinary transparent XAML root showed `000000` then `000000` while an underlying own-process fixture changed from `CC6622` to `2299CC`. It did not provide clear live transparency. This does not rule out community compositor workarounds.
- **Candidate approach:** WinUI 3 launcher plus a native Win32 layered/color-keyed, topmost, nonactivating selection window. The native window revealed both fixture colors without tint or freezing, and kept the existing foreground window. WPF was not needed. Actual game compatibility and final framework approval remain pending the user check.
- Release build passed with **0 warnings / 0 errors**. Agent checks passed **33 assertions**: ordinary Forward pass-through; activation down and matched up consumption even after Ctrl release/monitor crossing; selection clicks and delayed releases after Esc; other mouse buttons; preservation of a down already passed before activation; monitor boundaries; hit tests at 96/120/144/192 DPI with negative origins; hidden startup; native hook installation; actual monitor positioning; foreground preservation; clear live fixture repaint; all three word hits; explicit refresh only; dismissal; Quit while active; real removal of both hooks and window destruction.
- Actual native fixture checks ran at **2560×1440, 96 DPI**. Other scaling/negative-origin checks are deterministic coordinate cases, not claims of physical multi-monitor testing.
- The actual WinUI shell smoke check also passed: launch, native hooks installed, close through `Window.Closed`, `hooksRemoved=True`, `windowExists=False`.
- Source inspection confirms the mouse callback only routes input, reads Ctrl/monitor state, updates counters, and posts messages. Painting, logging, and future capture/OCR/network work remain outside callbacks. A 100,000-decision routing benchmark completed within one second; this is not a measurement of physical device/game latency. Runtime input stats log actual callback maximum timing every five seconds.
- Local diagnostics: `%LOCALAPPDATA%\Lexnip\prototype\overlay.log`, `agent-checks.txt`, `winui-probe.txt`. No screenshots, credentials, game text, or generated build output were committed. The native fixture samples composed pixels without saving images.

### Reproduce / launch

From `C:\Repos\lexnip`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1
```

Agent verification modes (quit a running instance first):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -Smoke -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\overlay.ps1 -WinUIProbe -NoBuild
```

The [prototype README](../../../prototypes/OverlayPrototype/README.md) includes the exact physical-game checklist. Sample targets are `volition`, `inland`, and `empire`. They alternate positions on explicit activation so refresh is observable without implementing OCR.

### Pending physical acceptance

- [ ] Windowed/borderless Disco Elysium stays live and clearly visible behind the overlay.
- [ ] Physical Ctrl + Forward consumes both edges, including releasing Ctrl first; ordinary Forward behavior is preserved after dismissal.
- [ ] Selecting multiple sample targets and blank space never advances game dialogue; hits align at the user's scaling.
- [ ] Explicit activation alone refreshes the displayed snapshot and target layout, on the cursor's monitor.
- [ ] Esc reliably restores input across repeated cycles, including dismissal during a held click.
- [ ] Quit from the active overlay removes the prototype and leaves game input available.

Desktop fixtures do not prove game input paths or compositor behavior. Exclusive fullscreen remains outside scope. Record the user's actual results, game mode, display scaling, any failures and affected rechecks here; append an Answer and resolve only after this pass succeeds.

## Comments

- October 11, 2026: Agent preparation completed, evidence and runnable instructions recorded, status changed to `ready-for-human`. All physical acceptance remains pending; no Answer/resolution claimed.

- October 11, 2026: Claimed for the user-authorized attended implementation. Established Git baseline on `main` and integration branch `integration/initial-design`. Scope is only 01; physical game acceptance remains pending. Native feasibility and required checks take precedence over the generic prototype skill's HTML/no-tests/throwaway-branch defaults.

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md), save reproducible run instructions and actual game evidence, and resolve this gate only after its human checks pass. Keep the selected overlay approach available to later implementers on the integration branch.
