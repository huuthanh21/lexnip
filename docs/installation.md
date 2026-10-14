# Installation and development

Lexnip has two independent channels. Daily use is a self-contained release installed for the current Windows user. Development stays in the checkout with a separate Windows identity and profile.

| Item | Daily use | Development |
| --- | --- | --- |
| Entry point | Start → Lexnip | `Run.cmd` / `Run.ps1` |
| Build | `Build.ps1`, Release configuration | `Build.ps1 -Development`, Debug configuration |
| Output | `dist/Lexnip` | `dist/Lexnip.Dev` |
| Installed files | `%LOCALAPPDATA%\Programs\Lexnip` | None |
| Executable | `Lexnip.exe` | `Lexnip.Dev.exe` |
| Package identity | `Lexnip.Prototype`, application `Prototype` | `Lexnip.Dev`, application `App` |
| Profile | `%USERPROFILE%\.lexnip` | `%USERPROFILE%\.lexnip-dev` |
| Fresh shortcut | Ctrl + Forward | Ctrl + Shift + Forward |
| Login startup | Optional Windows startup task | None |

## Commands

From the checkout, run `Install.ps1` or double-click `Install.cmd` to build and install/update daily use. `Install.ps1 -NoBuild` installs the existing release bundle. Add `-NoLaunch` to leave it stopped. An extracted release bundle contains its own `Install.cmd` and `Install.ps1`; these install that bundle without source code or an SDK.

`Run.ps1` builds and runs development. It gracefully quits only the dev instance in its output folder before rebuilding. `Run.ps1 -NoBuild` reuses that build; a second launch opens Settings in the existing instance. `scripts/lexnip.ps1` forwards its legacy diagnostic flags to this entry point. Debug XAML files and the merged `resources.pri` are included in the published dev app.

Use Installed apps in Windows Settings, or root `Uninstall.ps1`, to uninstall daily use. The installer uses the current user's Programs folder, Start menu, package registration, and uninstall registry key. Ordinary installation does not request elevation. Local certificate trust is the separate elevated prerequisite below.

## Identity and first setup

The self-contained build includes .NET, the Windows App SDK runtime, native OCR runtimes and pinned PP-OCRv6 weights/configuration. Production OCR needs no Windows English OCR language pack or activation-time download.

The sparse MSIX preserves app identity while keeping binaries at a stable external location. The accepted release's package family, application ID, native singleton, and protected connection location are retained. Development has separate identities, registration records, settings, and credentials, and never migrates the release's legacy account store. Gemini uses direct Google OAuth through Sign in beside Gemini in Settings → Accounts; its connection and provider choice are separate per channel. The integration is unofficial, based on pi-antigravity's internal API protocol. ChatGPT requests also require a separate official dev sign-in.

For local personal use, build and then explicitly trust the generated public certificate in elevated PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Install.ps1 -TrustCertificate
```

For dev, build with `Build.ps1 -Development`, then use `Run.ps1 -TrustCertificate`. A distributed release bundle supports `Launch.ps1 -TrustCertificate`. Only the public certificate ships; the non-exportable private key stays in the developer's Windows certificate store. Production distribution needs production signing; changing the publisher requires an identity migration plan.

## Launch and startup

Start menu launch runs the installed executable directly, without building, registering, or opening a console. First launch stays in the tray; subsequent manual launches open existing Settings. `--show-settings` also shows Settings on first launch. `--quit` gracefully exits the existing instance and succeeds when no instance is running.

Enable **Start Lexnip when I sign in** in Settings to use the Windows startup task. It is disabled by default and passes `--startup`, so duplicate login startup does not open Settings. Windows Settings and Task Manager remain authoritative: a task disabled by the user there cannot be silently re-enabled by Lexnip. Dev has no startup task. Different default shortcuts let both copies run together; input hooks consume a matching activation before passing it to the next hook.

## Migration, updates, and rollback

Quit the original V1 repository copy through its tray before first migration. Later installed builds support graceful exit during update. Source builds do not change the installed copy or its registration.

Installation validates identity metadata and signature, copies to staging, promotes the complete folder, and writes the Start menu and uninstall entries. OCR registration is the final commit step. Relocation caches the previous signed MSIX and records its external location; registration failure restores that identity. Installation failure restores the previous app folder, shortcut, and uninstall entry. Same-location updates retain registration when the identity version is unchanged; higher versions update it in place. Increment the manifest version when changing identity extensions. Keep product, package, and build metadata versions consistent.

Uninstall removes installed files, shortcut, uninstall entry, and its OCR/startup registration. It preserves the protected account grant, returning account registration, settings, and logs, and leaves dev untouched. Certificate trust is retained because both local channels may use the same signing certificate.

Runtime logs live at `<profile>/logs/lexnip-diagnostics.log`, outside replaceable binaries. Explicit native diagnostic reports stay beside their diagnostic executable. Failed staged checks copy reports to `.artifacts/checks/<bundle-name>` before cleanup.

## Verification

`scripts/check-deployment.ps1` runs isolated registration/rollback regressions with mocked Windows package commands and no app launch. Connection checks use synthetic credentials and responses. `Build.ps1 -AgentChecks` and its `-Development` variant run app and native activation fixtures. Run desktop checks sequentially because they open native windows.

After installation, quit daily Lexnip and run the installed `Launch.ps1 -SettingsSmoke` to verify hidden startup, correct OCR identity, Windows startup state, duplicate launch, tray actions, close/reopen, and Quit without inference or consent. Use `Run.ps1 -NoBuild -SettingsSmoke` for dev. Actual login startup should also be checked at a later sign-in; smoke does not sign the user out.

Verified on October 13, 2026: both channels built; 134 app assertions, 16 activation assertions, 68 connection assertions, and 14 deployment regressions passed. Installed and dev Settings smoke passed. Actual install/update/uninstall/reinstall left the dev process and identity intact and preserved the release's decrypted saved connection and shortcut contents. Start menu launch started the installed release. No inference or sign-in was performed; actual sign-out/sign-in startup was not exercised. Generated reports are retained under `.artifacts/checks`.

References: [packaging with external location](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/grant-identity-to-nonpackaged-apps), [Windows startup tasks](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.startuptask), and [package signing](https://learn.microsoft.com/en-us/windows/msix/package/sign-msix-package-guide).
