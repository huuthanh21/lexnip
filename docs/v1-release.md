# Lexnip V1

V1 was accepted on October 11, 2026. Acceptance covered the app as delivered. It did not cover separate display configurations.

The release provides contextual English word definitions, snapshot selection, explicitly requested Vietnamese sentence translation, configurable mouse/modifier activation, tray settings, dedicated secure ChatGPT connection, and complete Quit cleanup. The verified game setup is windowed/borderless Disco Elysium. Exclusive fullscreen and automatic startup remain outside V1's scope. Recognition quality depends on visible text; provider latency and availability vary.

## Maintained app

The following records the V1 handoff. Development and daily-use installation were subsequently separated; current commands and deployment behavior are documented in [installation details](installation.md) and the root README.

Run `Run.cmd` from the repository or launch `dist/Lexnip/app/Lexnip.exe` after its first setup through the script. `Build.ps1` produces a complete portable distribution from source. The app is kept in the repository as requested; no Programs-directory deployment or shortcuts are created.

Runtime native/OCR code and the identity manifest are owned by `src/Lexnip.App`. The retired prototype apps and launch scripts are removed. The useful 68 connection assertions live in a console check project under `tests`; 76 integrated assertions and native diagnostics remain available through the app's explicit check modes.

The executable/product labels are Lexnip. The existing signed package family, application ID, singleton mutex, account registration, protected grant and verified model split are preserved. Definitions use GPT-6-Luna / none; clicked translations use GPT-6.1-Sol / low. No new account consent is required by this cleanup.

## Cleanup verification

The maintained V1 app was rebuilt on October 11, 2026. All 76 integrated assertions and 68 isolated connection assertions passed. Native Settings checks passed for saved shortcut selection, hidden startup, tray opening, close/reopen, and complete Quit cleanup.

Normal launch through both `Run.cmd` and `dist/Lexnip/app/Lexnip.exe` was verified: each opened Settings through its own tray and exited successfully through Quit, removing the tray. The package signature is valid, its original OCR identity is retained, and the decrypted secure connection contents were unchanged across these checks. These cleanup checks required no new consent or real inference requests.

## Source reference

The [accepted V1 source](https://github.com/huuthanh21/lexnip/commit/42bfc7505a79db11ea5441b6fa3469e5a3f74ecf) remains in Git. See the [README](../README.md) for current usage and [architecture decisions](adr/) for provider history.
