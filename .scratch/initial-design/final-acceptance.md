# Lexnip v1 final acceptance

Status: preparation in progress. Ticket 08 and the overall spec remain unresolved.

This checklist consolidates physical acceptance for tickets 04–07. Agent verification does not check these boxes. Run actual sign-out/reconnection last to preserve the working connection during earlier checks.

Build revision, launch command, prerequisites, diagnostic locations and agent measurements will be recorded here after the integrated build is verified.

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
