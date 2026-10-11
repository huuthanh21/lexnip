# Lexnip app

The app combines a WinUI 3 tray/settings shell with a native Win32 layered overlay and input hooks. `Platform/` owns native interop, monitor capture/OCR, and immutable OCR snapshots. `Identity/AppxManifest.xml` defines the signed sparse identity required by Windows OCR. All runtime source is under `src`; there are no prototype dependencies.

Use root `Run.cmd` for normal startup and `Build.ps1` for a self-contained portable build in `dist/Lexnip`. The executable is `Lexnip.exe`. The original package family, application ID, signing key, singleton mutex and dedicated protected connection are retained so the existing Windows/OCR and account setup continues working.

## Behavior boundaries

`LookupController` coordinates one-shot activation, capture, streaming, Retry, cancellation and dismissal. Immutable `LookupState` updates carry generation/request IDs so late results cannot reopen or replace a newer lookup. Selection reuses its captured snapshot; activation explicitly refreshes it.

OCR enlarges monitor captures to twice their native dimensions by default to improve small-text recognition. Uniform scaling is capped at Windows OCR's maximum image dimension; captures exceeding that limit are downsampled. Recognized word bounds map back to native monitor coordinates for lookup and selection. Enlargement increases temporary bitmap memory and OCR time.

`DefinitionOverlay` draws without taking focus. Definition, source and translation regions scroll independently, and definition/translation Retry actions have distinct targets. `AppInputRouter` matches the exact configured mouse/modifier chord and balances intercepted press/release pairs. Native hook callbacks route input and post messages; OCR and network work execute outside the input thread.

`LexnipApplication` owns tray, Settings, account actions and terminal Quit. Closing Settings hides it. Quit cancels pending lookup and browser callbacks and removes the tray, overlay and hooks. Shortcut settings persist atomically and update input routing immediately. Unmodified Left/Right are rejected to preserve ordinary clicking.

Definitions use GPT-6-Luna / none with only the lookup target and captured nearby context. A provisional meaning streams first; richer metadata appears after completed structured validation. Translation is a separate clicked GPT-6.1-Sol / low request, retaining the original English definition and source. Context, definitions and translation use the complete text group shown in the activation container, from a single word or phrase to a paragraph; sentence punctuation never truncates it. There is no alternate provider or automatic translation.

## Identity and storage

The package family retains its original internal `Lexnip.Prototype` name and `Prototype` application ID; these identify the existing verified registration. Product display names and the executable are Lexnip. The launcher updates executable registration when migrating the earlier executable name and restores a recorded location on relocation failure. Certificate trust remains an explicit setup action.

`Lexnip.Connection` owns DPAPI-protected, owner-only account storage at `%USERPROFILE%\.lexnip\connection`. It migrates only Lexnip's own legacy store, retaining its encrypted rollback copy and preserving the saved host/client/model identity. Sign out clears usable tokens/scopes while retaining returning-registration identity. No Codex authentication files are read.

Production diagnostics are beside the executable and record safe timing/count/model/error metadata. Screenshots, source text, responses, credentials and account identities are excluded. No lookup history is stored.

## Verification

`--agent-checks` runs 104 isolated OCR/controller/input/translation/settings assertions and native layout/rendering checks. These include OCR enlargement, size limits and coordinate mapping, sampling the presented frame during hover and container redraws to catch transparent flashes, checking dimming, original glyph preservation, and wrapped Context highlights, plus Context expansion, full-group definition/translation requests in direct and selection modes, and selection without a popper. `--settings-smoke` verifies hidden startup, saved button selection, the WinUI tray flyout, tray Settings, close/reopen and Quit without inference or consent. `--smoke` captures the app's own desktop fixture twice and completes two real definitions plus two clicked translations, checking capture counts, source preservation and actual Quit cleanup. It is separate from physical game acceptance.

`--ui-preview` opens the same settings, overlay and tray UI with synthetic definition/translation providers. Sign-in, sign-out and saving shortcuts are disabled. No desktop capture or inference is made; capture exclusion is disabled only in this mode so the UI can be photographed. Quit the running app first, then run `dist/Lexnip/app/Lexnip.exe --ui-preview` after building and registering the portable app.

Settings uses the WinUI TitleBar, Mica and theme-resource card styles; the tray hosts a native WinUI MenuFlyout. The focus-free overlay retains its Win32 input/capture boundary and uses matching light/dark/high-contrast colors, rounded surfaces, a word/metadata header, a collapsed Context expander for the complete captured text group and an optional Vietnamese card. The expanded Context highlights the exact selected word occurrence in yellow, following wrapped lines and viewport scrolling. Selection dims the captured screen and preserves original text in rounded containers grouped with the same geometric paragraph heuristic as lookup context. Only the hovered English lookup target receives a translucent yellow highlight; clicking it opens its definition. The native-resolution screenshot stays in memory for the active lookup and freezes the visual positions along with the OCR snapshot until explicit reactivation. OCR scales independently of the backdrop. DirectWrite and Direct2D render definition text with natural glyph spacing and ClearType, using the same layout for measurement and drawing. Paints compose into a reusable memory bitmap and present the completed frame in one copy; the visible overlay never exposes its intermediate transparent clear. Hover redraws occur only when the hovered control or word changes. Selection placement happens during layout rather than painting. Short results size to their content; long results support region-specific wheel and button scrolling. The generated product icon is packaged in the executable, title bar, tray and sparse identity; see `Assets/README.md` for its source prompt and ICO conversion.

The merged WinUI resource index is published as `resources.pri` beside the executable. This filename works around [App SDK 1.8's resource discovery under sparse identity](https://github.com/microsoft/WindowsAppSDK/issues/6375); it is required for native control styles and localized strings.

The connection checks live under `tests/Lexnip.Connection.Checks` and run with `scripts/check-connection.ps1`. See the root README for commands and `docs/v1-release.md` for the accepted V1 scope.

Native layout fixtures dispatch their geometry changes to the overlay's owning thread. Changing those fields from the check runner can race an in-progress paint, move Retry/scroll targets, and produce intermittent false failures.

The native selection smoke mode initializes the same WinUI application resources as normal startup. Its live fixture flushes queued GDI drawing and waits for its background to appear on screen before a separate thread captures it for OCR. It checks actual screen dimming and saves `selection-preview.png` containing only its own fullscreen fixture with containers and a hovered word. Capture exclusion is disabled only for this fixture preview; explicit refresh still hides the overlay before OCR.
