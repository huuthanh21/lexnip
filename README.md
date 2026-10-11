# Lexnip

Lexnip is a personal Windows tray app for understanding English words on screen. It captures the cursor's monitor on activation, recognizes text locally with Windows OCR, and explains a selected word in its captured context. Click Translate for a Vietnamese sentence translation. The overlay keeps the foreground application focused.

V1 was accepted on October 11, 2026. All eight implementation tickets are resolved. The source of truth is `main`; the [spec](.scratch/initial-design/spec.md), [acceptance record](.scratch/initial-design/final-acceptance.md), and [integrated review](.scratch/initial-design/integrated-review.md) preserve the implementation evidence.

The private source repository is [huuthanh21/lexnip](https://github.com/huuthanh21/lexnip). The [publication record](docs/v1-publication.md) explains the requested commit attribution rewrite and maps historical build hashes to the published history.

## Run

On the verified Windows account, the accepted self-contained build remains in `.artifacts/v1/b2b703b8cf6f`. From this checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .artifacts/v1/b2b703b8cf6f/Launch.ps1
```

The build is local and is not committed to GitHub. Launch keeps Settings hidden. Open Settings through the notification-area icon; closing Settings returns to the tray. Quit removes hooks and overlays and cancels requests. The default activation is Ctrl + mouse Forward: point at a recognized word for direct lookup, or away from text to enter selection mode. Activate again to capture fresh text. Esc dismisses the overlay.

## Build and check

Development requires Windows x64, English Windows OCR, and .NET SDK 10.0.401. `scripts/overlay.ps1 -AgentChecks` installs the verified local SDK if it is absent. Then run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/connection.ps1 -Checks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/package.ps1
```

The offline checks use isolated synthetic credentials and capture/provider fixtures. They do not use the working ChatGPT grant. `scripts/lexnip.ps1 -Smoke` performs four real requests against controlled desktop text; it uses the connected account's plan allowance and is separate from game acceptance. Quit any running Lexnip or prototype before launching diagnostic modes.

Packaging produces a self-contained app and a signed sparse package. On another Windows account or machine, establish English OCR, explicitly trust the generated development certificate, and connect through official Sign in with ChatGPT. The private signing key and existing account grant are not distributed. See [app documentation](src/Lexnip.App/README.md) for architecture, settings, diagnostics, and connection behavior.

## Repository layout

- `src/Lexnip.App`: integrated WinUI tray shell, native overlay/input, OCR coordination, and agent checks.
- `src/Lexnip.Connection`: dedicated secure ChatGPT connection and response validation.
- `prototypes`: retained feasibility implementations and checks. Some native/OCR files are linked into the integrated app, so these directories are required to build it.
- `scripts`: build, launch, package, and diagnostic commands.
- `.scratch/initial-design`: resolved spec, tickets, and acceptance evidence.
- `docs`: domain decisions and repository conventions.

Builds, diagnostic logs, captures, certificates, and credentials stay outside tracked source. The account grant is protected with Windows DPAPI and an owner-only ACL at `%USERPROFILE%\.lexnip\connection`; settings live separately at `%USERPROFILE%\.lexnip\settings.json`. Definitions use GPT-6-Luna / none; clicked translations use GPT-6.1-Sol / low. The verified game setup is windowed/borderless; exclusive fullscreen is outside V1's scope.
