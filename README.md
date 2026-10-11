# Lexnip

Lexnip is a personal Windows tray app for understanding English words on screen. It captures the cursor's monitor on activation, recognizes text locally with Windows OCR, and explains a selected word in its captured context. Click Translate for a Vietnamese sentence translation. The overlay keeps the foreground application focused.

V1 was accepted on October 11, 2026. All eight implementation tickets are resolved. The source of truth is `main`; the [spec](.scratch/initial-design/spec.md), [acceptance record](.scratch/initial-design/final-acceptance.md), and [integrated review](.scratch/initial-design/integrated-review.md) preserve the implementation evidence.

The private source repository is [huuthanh21/lexnip](https://github.com/huuthanh21/lexnip). The [publication record](docs/v1-publication.md) explains the requested commit attribution rewrite and maps historical build hashes to the published history.

## Run

Double-click `Run.cmd`, or run this from the checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Run.ps1
```

The script launches the portable app in `dist/Lexnip` and returns while Lexnip runs in the tray. The app stays in this repository; no copy to a Windows Programs directory or Start Menu shortcut is created. If the app files are missing, it builds from the checkout first. Use `Run.ps1 -Build` after changing or pulling source to rebuild and launch. Launch keeps Settings hidden. Open Settings through the notification-area icon; closing Settings returns to the tray. Quit removes hooks and overlays and cancels requests. The default activation is Ctrl + mouse Forward: point at a recognized word for direct lookup, or away from text to enter selection mode. Activate again to capture fresh text. Esc dismisses the overlay.

## Build and check

Development requires Windows x64, English Windows OCR, and .NET SDK 10.0.401. `scripts/overlay.ps1 -AgentChecks` installs the verified local SDK if it is absent. Then run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File Run.ps1 -SettingsSmoke
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/connection.ps1 -Checks
```

`Build.ps1` publishes a complete self-contained app without launching it. It prepares the new build in a temporary folder and replaces `dist/Lexnip` only after success, restoring the previous folder if replacement fails and removing temporary folders after success. Quit Lexnip before rebuilding. `-AgentChecks` runs the existing 76 offline assertions before replacing the current build. The offline checks use isolated synthetic credentials and capture/provider fixtures. They do not use the working ChatGPT grant. `Run.ps1 -SettingsSmoke` verifies tray/window/Quit behavior without inference or consent. `scripts/lexnip.ps1 -Smoke` performs four real requests against controlled desktop text; it uses the connected account's plan allowance and is separate from game acceptance. Quit any running Lexnip or prototype before launching diagnostic modes.

Packaging produces a self-contained app and a signed sparse package. On another Windows account or machine, establish English OCR, explicitly trust the generated development certificate, and connect through official Sign in with ChatGPT. The private signing key and existing account grant are not distributed. See [app documentation](src/Lexnip.App/README.md) for architecture, settings, diagnostics, and connection behavior.

## Portable app files

`dist/Lexnip` contains the runnable app, its required libraries and the signed identity used by Windows OCR. Keep this folder together while running from the repository. After `Run.ps1` sets the existing package's location, you can also launch `dist/Lexnip/app/OverlayPrototype.exe` directly; its historical executable name preserves the verified application identity. A copied executable by itself is insufficient. These compiled files are ignored by Git and can be rebuilt from `main`.

The previous `.artifacts` directory, verification logs and obsolete compiled intermediates were archived outside the workspace under `C:\Repos\lexnip-backups`. They are not needed for normal startup. Future source builds may regenerate ignored `bin`/`obj` folders; those are compiler intermediates and are separate from the portable app. The account connection and settings remain at `%USERPROFILE%\.lexnip`. The originally accepted V1 bundle is preserved in the local recovery backup, with its provenance recorded in the acceptance document.

## Repository layout

- `src/Lexnip.App`: integrated WinUI tray shell, native overlay/input, OCR coordination, and agent checks.
- `src/Lexnip.Connection`: dedicated secure ChatGPT connection and response validation.
- `prototypes`: retained feasibility implementations and checks. Some native/OCR files are linked into the integrated app, so these directories are required to build it.
- `scripts`: build, launch, package, and diagnostic commands.
- `.scratch/initial-design`: resolved spec, tickets, and acceptance evidence.
- `docs`: domain decisions and repository conventions.

Builds, diagnostic logs, captures, certificates, and credentials stay outside tracked source. The account grant is protected with Windows DPAPI and an owner-only ACL at `%USERPROFILE%\.lexnip\connection`; settings live separately at `%USERPROFILE%\.lexnip\settings.json`. Definitions use GPT-6-Luna / none; clicked translations use GPT-6.1-Sol / low. The verified game setup is windowed/borderless; exclusive fullscreen is outside V1's scope.
