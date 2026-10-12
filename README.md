# Lexnip

Lexnip is a Windows tray app for understanding English words on screen. It recognizes text locally, explains a word in its captured context, and translates the source sentence into Vietnamese when requested. The overlay keeps the foreground application focused.

V1 is complete and accepted. Source is maintained on `main` in the private [huuthanh21/lexnip](https://github.com/huuthanh21/lexnip) repository. See the [V1 release record](docs/v1-release.md).

## Run

Double-click **Run.cmd**. Lexnip starts in the tray and the launcher closes. Open Settings from the tray icon; closing Settings returns to the tray. Choose Quit to exit.

- **Ctrl + mouse Forward** over a word: direct lookup.
- Activate away from a word: selection mode; click a highlighted word.
- Activate again: capture fresh text.
- **Esc**: dismiss the overlay.
- **Translate sentence**: request Vietnamese translation of the captured source.

Change the shortcut and manage your ChatGPT connection in Settings. The app is intended for windowed or borderless applications, including the verified Disco Elysium setup.

The portable app lives in `dist/Lexnip`. After the first launch establishes its Windows OCR identity, you can also run `dist/Lexnip/app/Lexnip.exe` directly. Keep the complete app folder together. The app runs from this repository; no Programs-directory deployment or shortcuts are created.

## Build

Quit Lexnip, then run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1
```

`Run.ps1 -Build` rebuilds and launches. A missing portable build is built on first launch. Building requires Windows x64; the script installs the pinned .NET 10.0.401 SDK locally if absent and restores its dependencies. Completed output replaces `dist/Lexnip`; failed builds preserve the existing app.

English Windows OCR must be installed. On a fresh Windows setup, build first, explicitly trust the generated public development certificate with `Run.ps1 -TrustCertificate` in an elevated PowerShell, then connect through official Sign in with ChatGPT. The existing account connection is never distributed with a build.

## Check

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/check-connection.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Run.ps1 -SettingsSmoke
```

The 132 integrated assertions and 68 connection assertions use controlled fixtures and isolated synthetic credentials. Settings smoke verifies native tray/window/Quit behavior without inference or consent. The optional development command `scripts/lexnip.ps1 -Smoke` performs four real requests against the app's own text fixture and uses the connected account's allowance.

## Source and data

- `src/Lexnip.App`: WinUI shell, native overlay/input, OCR, settings, and signed identity manifest.
- `src/Lexnip.Connection`: dedicated secure ChatGPT connection and response validation.
- `tests/Lexnip.Connection.Checks`: isolated connection regression checks.
- `scripts`: tooling, packaging, and diagnostics.
- `docs`: architecture decisions, release record, and repository conventions.

The account grant is protected with Windows DPAPI and an owner-only ACL at `%USERPROFILE%\.lexnip\connection`; shortcuts live separately in `%USERPROFILE%\.lexnip\settings.json`. Definitions use GPT-6-Luna / none; clicked translations use GPT-6.1-Sol / low. No lookup history or screenshots are saved. Diagnostics contain timing, counts, models, and safe failure categories.

`dist`, compiler intermediates, logs, and credentials are excluded from Git. Retired prototypes, implementation notes, and original verification evidence are recoverable from Git history and local backups outside this workspace.
