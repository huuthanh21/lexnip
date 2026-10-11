# Lexnip app

The app combines a WinUI 3 tray/settings shell with a native Win32 layered overlay and input hooks. `Platform/` owns native interop, monitor capture/OCR, and immutable OCR snapshots. `Identity/AppxManifest.xml` defines the signed sparse identity required by Windows OCR. All runtime source is under `src`; there are no prototype dependencies.

Use root `Run.cmd` for normal startup and `Build.ps1` for a self-contained portable build in `dist/Lexnip`. The executable is `Lexnip.exe`. The original package family, application ID, signing key, singleton mutex and dedicated protected connection are retained so the existing Windows/OCR and account setup continues working.

## Behavior boundaries

`LookupController` coordinates one-shot activation, capture, streaming, Retry, cancellation and dismissal. Immutable `LookupState` updates carry generation/request IDs so late results cannot reopen or replace a newer lookup. Selection reuses its captured snapshot; activation explicitly refreshes it.

`DefinitionOverlay` draws without taking focus. Definition, source and translation regions scroll independently, and definition/translation Retry actions have distinct targets. `AppInputRouter` matches the exact configured mouse/modifier chord and balances intercepted press/release pairs. Native hook callbacks route input and post messages; OCR and network work execute outside the input thread.

`LexnipApplication` owns tray, Settings, account actions and terminal Quit. Closing Settings hides it. Quit cancels pending lookup and browser callbacks and removes the tray, overlay and hooks. Shortcut settings persist atomically and update input routing immediately. Unmodified Left/Right are rejected to preserve ordinary clicking.

Definitions use GPT-6-Luna / none with only the lookup target and captured nearby context. A provisional meaning streams first; richer metadata appears after completed structured validation. Translation is a separate clicked GPT-6.1-Sol / low request, retaining the original English definition and source. Ambiguous sentence boundaries fall back to the captured block. There is no alternate provider or automatic translation.

## Identity and storage

The package family retains its original internal `Lexnip.Prototype` name and `Prototype` application ID; these identify the existing verified registration. Product display names and the executable are Lexnip. The launcher updates executable registration when migrating the earlier executable name and restores a recorded location on relocation failure. Certificate trust remains an explicit setup action.

`Lexnip.Connection` owns DPAPI-protected, owner-only account storage at `%USERPROFILE%\.lexnip\connection`. It migrates only Lexnip's own legacy store, retaining its encrypted rollback copy and preserving the saved host/client/model identity. Sign out clears usable tokens/scopes while retaining returning-registration identity. No Codex authentication files are read.

Production diagnostics are beside the executable and record safe timing/count/model/error metadata. Screenshots, source text, responses, credentials and account identities are excluded. No lookup history is stored.

## Verification

`--agent-checks` runs 76 isolated controller/input/translation/settings assertions and native layout checks. `--settings-smoke` verifies hidden startup, saved button selection, tray Settings, close/reopen and Quit without inference or consent. `--smoke` captures the app's own desktop fixture twice and completes two real definitions plus two clicked translations, checking capture counts, source preservation and actual Quit cleanup. It is separate from physical game acceptance.

The connection checks live under `tests/Lexnip.Connection.Checks` and run with `scripts/check-connection.ps1`. See the root README for commands and `docs/v1-release.md` for the accepted V1 scope.
