# Lexnip

Lexnip is a Windows tray app for understanding English words on screen. It recognizes text locally and returns an English definition and a Vietnamese word meaning for the sense in the captured context. Mouse lookups keep the foreground application focused.

V1 is complete and accepted. Source is maintained on `main` in the private [huuthanh21/lexnip](https://github.com/huuthanh21/lexnip) repository. See the [V1 release record](docs/v1-release.md).

## Install and use

Double-click **Install.cmd** to build and install Lexnip for your Windows account, or update the installed copy. Launch **Lexnip** from Start. It opens Settings and adds its tray icon. Closing Settings returns to the tray, and Quit exits. Launching it again opens Settings on the existing instance.

The complete self-contained app is installed at `%LOCALAPPDATA%\Programs\Lexnip`, independently of the repository. Installation creates a Start menu shortcut and an entry in Windows Settings → Apps → Installed apps. Enable **Start Lexnip when I sign in** in Lexnip Settings if desired; startup is off by default. Uninstall through Installed apps or root `Uninstall.ps1`; settings and the protected ChatGPT connection are preserved.

- **Ctrl + mouse Forward** over a word: direct lookup.
- Activate away from a word: selection mode; click a highlighted word.
- Activate again: capture fresh text.
- **Esc**: dismiss the overlay.
- **Vietnamese meaning**: open the word meaning in the definition overlay without another request.
- **Translate context**: request a Vietnamese translation of the full captured source.

Word lookups and context translations send the executable name and title of the window where you start the lookup, when available. For a lookup in Satisfactory, Lexnip sends `FactoryGameSteam.exe` and `Satisfactory`. Lexnip asks the provider to use these as hints for terminology and tone. Lexnip does not send the full executable path.

Change the shortcut and choose your provider in Settings. Gemini through direct Antigravity OAuth is the default; ChatGPT remains an alternative. Each provider has separate model and reasoning settings for word definitions and context translation. Settings offers Low, Medium, and High for Gemini 3.8 Flash Tiered and discovers other reasoning choices with the model list. It shows Automatic when it cannot identify any choices. The app is intended for windowed or borderless applications, including the verified Disco Elysium setup.

OCR runs locally through bundled PP-OCRv6 models and needs no Windows English OCR language pack. On a fresh machine, build first, explicitly trust the generated public development certificate with `Install.ps1 -TrustCertificate` in an elevated PowerShell, then install and connect your chosen provider. In Settings → Accounts, click **Sign in** beside Gemini, then complete browser consent. Both accounts can stay signed in; choosing Gemini or ChatGPT above Accounts takes effect immediately. The Antigravity connection is unofficial and adapts [pi-antigravity](https://github.com/Rahularya01/pi-antigravity)'s internal protocol and Google desktop OAuth registration; no CLI or API key is required. See the [source review](docs/research/antigravity-oauth-provider.md) for its authentication and support boundaries. The ChatGPT option uses official Sign in with ChatGPT. This personal installation uses local development signing; public distribution needs production signing. No account connection is included in a build.

See [installation details](docs/installation.md) for layout, migration, rollback, and certificate setup.

### Xbox gamepad lookup

Connect one Xbox controller. Enable **Gamepad shortcut** in Settings and keep **Guide** selected for the Xbox button. Guide detection requires the installed [Microsoft GameInput runtime](https://learn.microsoft.com/en-us/gaming/gdk/docs/features/common/input/overviews/input-nuget). If Guide opens Game Bar or Steam, disable the conflicting controller shortcut. You can instead bind one ordinary button or two held together. Pick controls that do nothing in the game before Lexnip takes focus.

Press the shortcut in a windowed game. Lexnip opens selection mode only if Windows grants it foreground focus. Move the separate gamepad pointer with the left stick, use **A** to choose a word or press an overlay button, and use the right stick to scroll the panel under the pointer. **B** closes the definition and keeps the selection. Press **B** again to exit selection mode. Lexnip returns focus after you release the controls. The mouse shortcut still opens the focus-free overlay.

### Freeze game during lookup

Enable **Freeze game during lookup** in Settings to suspend the foreground app during a mouse or controller lookup. It is off by default and applies across apps, without a per-game list. Use it for offline games. Lexnip captures the subtitle first, then suspends the app without opening its pause menu. End the lookup to resume. With a controller, close selection mode and release the controls. Switching apps also releases the freeze. If Windows does not allow the suspension, lookup still works without it.

## Develop

Double-click **Run.cmd**, or run `Run.ps1`. This builds and runs **Lexnip Dev** with Debug configuration. `Run.ps1 -NoBuild` reuses the build and opens existing Settings on a second launch. A normal rebuild gracefully closes the previous dev instance; installed Lexnip keeps running.

Development output lives in `dist/Lexnip.Dev`. Its executable, package identity, singleton, registration metadata, settings, and protected provider connections are separate from daily use. Its fresh shortcut is **Ctrl + Shift + Forward**. Both Google and ChatGPT require their own dev sign-in. It has no login startup task. For a fresh machine's dev identity, use `Run.ps1 -TrustCertificate` in elevated PowerShell after building.

## Build

Build the release bundle without installing it:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1
```

`Build.ps1 -Development` builds the dev bundle. Building requires Windows x64; the script installs the pinned .NET 10.0.401 SDK locally if absent and restores dependencies. Completed builds replace their own distribution folder; failed builds preserve the existing build. An installed copy can keep running during a build.

Release output in `dist/Lexnip` includes its own `Install.cmd` and can be copied as a complete folder to install on another machine. `Install.ps1 -NoBuild` installs that existing bundle; `-NoLaunch` installs without starting the app. Installation gracefully exits a running release copy before replacing files. The original V1 build must be quit through its tray for the first migration.

## Check

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1 -Development -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/check-connection.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/check-deployment.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Run.ps1 -NoBuild -SettingsSmoke
```

The 212 app assertions and 186 connection assertions use controlled fixtures and isolated synthetic credentials. They cover per-action model routing, account-specific catalogs, cached lists, and provider rejection without fallback. Google checks also exercise PKCE/state, code exchange, encrypted storage, renewal, independent requests, SSE streaming, cancellation and safe failures. Deployment checks use isolated files and mocked package registration, without installing or starting an app. Settings smoke verifies package identity, repeated launch, saved provider, startup state, tray/window/Quit behavior without inference or consent. Run desktop checks sequentially; they open native fixture windows. The optional `Run.ps1 -Smoke` performs four real requests against the app's own text fixture using the selected provider's allowance.

## Source and data

- `src/Lexnip.App`: WinUI shell, native overlay/input, OCR, settings, and signed identity manifest.
- `src/Lexnip.Connection`: protected ChatGPT and Google connections, direct provider requests and response validation.
- `tests/Lexnip.Connection.Checks`: isolated connection regression checks.
- `scripts`: tooling, packaging, and diagnostics.
- `docs`: architecture decisions, release record, and repository conventions.

Provider grants are protected with Windows DPAPI and owner-only ACLs at `%USERPROFILE%\.lexnip\connection`; Google uses its own `antigravity/antigravity.dpapi` file. Shortcuts live in `settings.json`. The provider, model and reasoning choices live in `provider.json`. Gemini defaults to `gemini-3.8-flash-tiered` with Low reasoning for both actions. Settings also offers Medium and High. Lexnip disables thought output. ChatGPT defaults to GPT-6-Luna for definitions and GPT-6.1-Sol for translations. It uses the available reasoning metadata or leaves reasoning to the provider. Lexnip refreshes the catalogs for connected accounts at startup and after sign-in or reconnect. If a refresh fails, Settings shows the last list for that account when available. Each Gemini request supplies Lexnip's own system instruction and the current lookup's text and application metadata, without conversation history or tools. This controls the client prompt; server-side instructions remain unknown. Both providers get a structured definition schema. Lexnip validates completed replies locally. Lexnip does not save lookup history or screenshots. Diagnostics contain timing, counts, models, and safe failure categories. Google sign-in uses PKCE and loopback port 51121; optional `LEXNIP_ANTIGRAVITY_CLIENT_ID` and `LEXNIP_ANTIGRAVITY_CLIENT_SECRET` overrides require an OAuth client eligible for these internal scopes and endpoints.

Runtime logs are at `%USERPROFILE%\.lexnip\logs\lexnip-diagnostics.log`. Development uses `%USERPROFILE%\.lexnip-dev` for its separate settings, connection, logs, and tooling. Explicit diagnostic reports remain in their build's app directory.

`dist`, compiler intermediates, logs, and credentials are excluded from Git. Retired prototypes, implementation notes, and original verification evidence are recoverable from Git history and local backups outside this workspace.
