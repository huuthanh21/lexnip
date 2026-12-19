# Contributing to Lexnip

## Build and run

Use Git and Windows PowerShell on an x64 Windows machine. Clone the repository rather than downloading a source archive. The build records the Git revision and provisions the pinned .NET SDK if needed. The first build needs internet access to restore dependencies.

From the checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Run.ps1
```

`Run.ps1` builds and launches Lexnip Dev. It keeps its settings and ChatGPT sign-in separate from installed Lexnip. Both channels use the Antigravity CLI's sign-in for Gemini. The dev shortcut defaults to **Ctrl + Shift + mouse Forward**. Use `Run.ps1 -NoBuild` to reuse `dist/Lexnip.Dev`.

To build and install the daily-use app locally:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Install.ps1
```

Run the same command to update after development. The build goes in `dist/Lexnip`. Add `-NoBuild` to install a build you already made. The local setup registers a sparse Windows package. If Windows rejects the development certificate, follow the [local certificate setup](docs/installation.md#identity-and-first-setup) for a build you made yourself. Launch installed Lexnip from Start and remove it through **Settings → Apps → Installed apps**.

## Run checks

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1 -Development -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/check-connection.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/check-deployment.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Run.ps1 -NoBuild -SettingsSmoke
```

Run desktop checks one at a time because they open native windows. These commands do not require provider sign-in or make inference requests. The optional `Run.ps1 -NoBuild -Smoke` makes real requests against the selected provider. See the [app diagnostics](src/Lexnip.App/README.md#verification) and [OCR fixtures](tests/ocr-corpus/README.md) for focused checks.

## Build a release

Set `<Version>` in [`src/Lexnip.App/Lexnip.App.csproj`](src/Lexnip.App/Lexnip.App.csproj) to `MAJOR.MINOR.PATCH`. Increment PATCH for fixes, MINOR for new compatible features, and MAJOR for incompatible changes. The app, local build metadata, setup version, and setup filename use this number. The sparse Windows identity has its own version.

To build a release, commit the version and tag that commit with `v` plus the version. For example, if `<Version>` is `1.1.0`:

```powershell
git tag -a v1.1.0 -m "Lexnip 1.1.0"
git push origin v1.1.0
```

The **Windows release** workflow builds Setup on Windows x64, checks installation and uninstall, and attaches the EXE to a draft GitHub Release. It rejects a tag that does not match the project version. Use **Actions → Windows release → Run workflow** to download a preview artifact without creating a release.

Before publishing the draft, resolve the redistribution items under **Unresolved** in the [OpenCV runtime notices](docs/opencv-third-party-notices.txt).

To build Setup locally, install Inno Setup 6.7 and Visual Studio or Build Tools with **Desktop development with C++**. Run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1
```

The EXE is under `dist/installers`. Run `scripts/check-installer.ps1 -Setup <path-to-setup.exe>` on a clean Windows account to check the installer without changing an existing Lexnip installation.

## Report a bug

Open a [GitHub issue](https://github.com/huuthanh21/lexnip/issues) with the Lexnip version or Git commit, Windows version, reproduction steps, and what you expected. For lookup bugs, include the app or game, window mode, and whether you used the mouse or a gamepad. For provider bugs, include the provider, model, and error message.

Share only the relevant lines of `%USERPROFILE%\.lexnip\logs\lexnip-diagnostics.log` or the `.lexnip-dev` equivalent after reviewing them. Do not attach your profile folder, account grants, or screenshots with private text.

## Submit a change

Keep pull requests scoped to one problem. Describe what changed and list the checks you ran. For changes to the overlay or input, include the Windows and input setup you used to verify them.
