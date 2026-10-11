# Lexnip v1 final acceptance

Status: accepted. The user gave the final pass on October 11, 2026: "It works fine. I'll give it a pass". Ticket 08 is resolved and the overall v1 spec is complete.

This records overall user acceptance of the handed-off build. Separate results for each numbered step, additional display configurations and new game timing measurements were not supplied; the agent does not claim to have observed them. The checklist below remains the reproducible verification procedure.

This checklist consolidates physical acceptance for tickets 04–07. Agent verification does not check these boxes. Run actual sign-out/reconnection last to preserve the working connection during earlier checks.

## Build and launch

Integration branch at acceptance: `integration/initial-design`; V1 is now consolidated on `main`. Verified build revision before the requested Git attribution rewrite: `b2b703b8cf6f77d66696e5e701fb4bf9ad14ea4e`, corresponding to published source revision `42bfc7505a79db11ea5441b6fa3469e5a3f74ecf`. See the [publication record](../../docs/v1-publication.md) and [history map](../../docs/v1-history-map.tsv). Later tracker-only commits do not change this build. During the subsequent launcher cleanup, the complete accepted bundle was archived intact at `C:\Repos\lexnip-backups\launch-cleanup-20261011-173704\legacy-artifacts\v1\b2b703b8cf6f`. Its original executable and acceptance metadata are retained as historical evidence/rollback.

For normal startup from `main`, double-click `Run.cmd` or run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "C:\Repos\lexnip\Run.ps1"
```

The launcher uses the portable `dist/Lexnip` app, points the existing signed sparse identity at its repo location and starts Lexnip in the tray, then returns. Open Settings through the tray. Keep the complete current app folder in place. `Build.ps1` rebuilds source separately; `Run.ps1 -Build` rebuilds and launches. Quit an existing Lexnip/prototype instance before relaunching or rebuilding. The SDK is needed to build, but is not needed to run an existing complete app folder.

English Windows OCR, the existing `Lexnip.Prototype` 0.2.0.0 identity, and the dedicated development certificate are verified on this Windows account. Its public certificate is already trusted in LocalMachine/TrustedPeople and is valid until October 11, 2027. The bundle reused the existing protected ChatGPT connection without consent. No further installation or consent action is currently needed. On another Windows setup, English OCR must be installed and the bundle's development certificate trusted; the explicit `Launch.ps1 -TrustCertificate` setup command requires an elevated PowerShell window. An account connection must be established through official consent there; the working grant is not distributed with the build.

To reproduce the build, use a clean checkout of the recorded revision, the local .NET 10.0.401 SDK at `%LOCALAPPDATA%\Lexnip\tooling\dotnet`, restored Windows SDK BuildTools 10.0.26100.4654, and this account's existing nonexportable development signing key, then run `scripts/package.ps1 -OutputDirectory <absolute-bundle-path>`. `scripts/overlay.ps1 -AgentChecks` establishes the recorded local tooling if absent. The signed bundle contains only the public certificate. `build-info.json` records the revision, identity, models and the user's final acceptance. Rebuilt bundles start with acceptance pending until separately accepted.

## Verified agent results

- Clean Release build/publish; no compiler warnings or errors. Signed sparse package verified as valid; bundled launcher installed the same `Lexnip.Prototype_b0hzhfm474tr8` family at the permanent bundle path.
- 76 integrated offline assertions passed, including direct/selection translation, punctuation fallback, cancellation and late-result rejection, definition Retry during translation, independent simultaneous Retry actions, binding persistence, isolated connection sign-out/reconnection, and terminal Quit guards. Native checks cover separate Retry click targets, long-text scrolling to the final lines at a controlled 200% layout, outside dismissal, and preservation of foreground focus. This is not physical monitor/game acceptance.
- 68 secure-connection regression assertions passed using isolated synthetic credentials/responses. The working user grant was preserved.
- Native Settings checks passed: saved mouse button selected, hidden startup/tray, open, close-to-tray, reopen, and Quit cleanup. The previously suspected ComboBox initialization problem did not reproduce; explicit initialization after adding items remains.
- Independent Standards and Spec reviews completed; all 1 Standards and 3 Spec findings fixed and re-reviewed with no new concrete findings. See [integrated review](integrated-review.md).
- Final bundled real smoke passed two definitions plus two clicked Vietnamese translations with exactly two monitor captures, no inference on away activation, no translation before click, own-UI exclusion on refresh, unchanged source/definitions, saved host/account/model preservation, and actual Quit removing the tray/overlay/hooks. It used only the app's controlled text fixture.

| Final bundled measurement | Direct lookup | Selection lookup |
| --- | ---: | ---: |
| Capture plus OCR | 143.0 ms | 119.7 ms |
| Activation/selection to first meaning | 3186.1 ms | 2347.3 ms |
| Clicked Vietnamese translation | 5408.6 ms | 4166.0 ms |

Both OCR measurements met the one-second target; direct first meaning missed the three-second target. A prior integrated run measured 6043.3 ms direct first meaning, so provider delay remains variable as previously accepted. Direct completed definition presentation in the final bundle took 4810.8 ms. These are agent fixture measurements; the user accepted the working app without supplying additional game measurements.

Original reports remain in the archived accepted bundle's `app` folder: `agent-checks.txt`, `integrated-smoke.txt`, `settings-smoke.txt`, and `agent-preparation.log`. The old root `.artifacts/evidence/` connection and prior feature/review reports were also archived under `C:\Repos\lexnip-backups` during portable-app cleanup. The old review smoke's `completedMs=19853.7` meant the whole four-request workflow, not direct completion; the final bundle reports separate direct timing correctly. Agent diagnostic history is separate from manual-game diagnostics. Your manual run creates a fresh `dist\Lexnip\app\lexnip-diagnostics.log` containing timing/counts/model and safe error categories, without captures, source text, answers or credentials. Use timestamps from your game session when reporting latency.

## Human checklist

1. **Install and launch:** Follow the recorded one-command launch on this Windows account. Confirm the app starts in the tray, Settings opens, connection status is useful, and automatic startup has not been enabled.
2. **Direct lookup:** In windowed/borderless Disco Elysium, point at an English word and activate. Confirm immediate loading, one definition overlay, contextual English meaning/part of speech, captured source sentence, and applicable usage labels/synonyms/IPA/CEFR. Confirm the game stays live. Close with an outside click, then repeat and close with Esc.
3. **Selection and snapshot:** Activate away from text. Click several words and blank areas; confirm dialogue never advances. Let the underlying dialogue change independently: recognized positions/context must persist until explicit activation refreshes OCR. Refresh with Lexnip UI visible and confirm its own words are excluded. Esc closes selection and its definition together and restores game input.
4. **Translation:** In each lookup mode, click Translate sentence. Confirm Vietnamese appears beside the unchanged English meaning/source and no translation occurs before the click. Check a complete sentence and a captured fragment with unclear punctuation; the latter uses the captured block without invented off-screen text.
5. **Races and failures:** Switch words rapidly while definitions/translations load, then close during loading. Confirm old results never replace the latest word or reopen the UI. Temporarily disconnect the network, observe a useful failure and Retry, keep selection available, restore the network and retry. Agent checks cover simulated provider limits; report an actual limit if encountered.
6. **Displays and input:** At your normal scaling and each monitor you use, verify word hits align and activation captures the cursor monitor. Confirm both activation mouse edges are consumed, including releasing the modifier first. Confirm ordinary Forward behavior returns after dismissal, selection clicks are intercepted, and Esc/Quit restore game input. Additional untested monitors/scaling remain unverified.
7. **Rebinding and persistence:** In Settings, apply another supported binding. Confirm the old chord stops activating/being consumed, the new chord works physically, and settings persist after Quit/manual relaunch. Restore your preferred binding.
8. **Latency and recognition:** Perform several direct activations and selections on real dialogue. Record OCR and activation/selection-to-first-meaning measurements from diagnostics, recognition quality, missed one-second/three-second targets, and any usability problem. Targets are measurements, not guarantees.
9. **Scope and cleanup:** Confirm there is no saved vocabulary/history, screenshot persistence, Anki, offline dictionary, phrase selection, OCR editing, continuous OCR, or exclusive-fullscreen requirement. Quit while a request is pending; confirm overlays/tray/hooks disappear and game input remains available.
10. **Sign-out/reconnection last:** Sign out through Settings, verify visible disconnected behavior and failed lookups with Retry, then reconnect using official browser consent if requested. Confirm the connection works after manual relaunch. Do not share credentials or authorization URLs.

Report the build revision and numbered steps that passed or failed. For a failure include the word/action, lookup mode, monitor/scaling, visible message, and approximate time. Diagnostic timing/counts may be shared; credentials and game screenshots are not needed. Only affected checks need to be repeated after fixes.
