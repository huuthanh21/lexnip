# Lexnip v1 ticket proposal

Approved by the user and published on October 11, 2026. Individual tickets and execution checkpoints are indexed in [tickets.md](tickets.md). Source: [approved spec](spec.md), [glossary](../../GLOSSARY.md), and [ADR 0001](../../docs/adr/0001-chatgpt-plan-for-v1.md).

Execution ownership was revised with user authorization on October 11, 2026. The per-ticket files are authoritative for current acceptance criteria: 01–03 remain attended feasibility gates, 04–07 close on agent checks, and 08 consolidates final game acceptance. Follow [the implementation strategy](implementation-strategy.md). The behavioral breakdown below and dependency graph remain the original approved product scope; physical game proof for 04–07 is now recorded in 08 rather than blocking each implementation ticket.

The repo contains documentation only, so no prefactoring is needed. Each implementation ticket delivers a runnable user workflow; each prototype answers a specific feasibility question. Published tickets use the canonical ready-for-agent triage status and explicit blocking edges.

## 01: Prove the live game overlay and activation shortcut

Type: prototype
Blocked by: None (can start immediately)

**What it delivers:** A runnable native overlay prototype over windowed/borderless Disco Elysium, activated with Ctrl + Forward, with sample word targets the user can select while the game stays visible and live.

- [ ] Start with WinUI 3 and verify clear transparency over the live game; evaluate a native Win32 overlay or WPF fallback only if needed.
- [ ] Ctrl + Forward opens/refreshes the prototype, consumes the matched button down/up, and leaves ordinary Forward behavior available when not used for activation.
- [ ] Selection clicks, including blank-space clicks, do not reach the game; Esc closes the overlay and restores game input.
- [ ] Verify positioning and hit testing at the user's display scaling; Quit removes the overlay and hooks.
- [ ] Keep the mouse hook responsive by dispatching other work outside it.
- [ ] Provide one-command run instructions and record the chosen overlay approach, evidence, and remaining game compatibility limits. Setup belongs to the prototype, not a separate tooling ticket.

## 02: Prove monitor OCR and reconstruct lookup context

Type: prototype
Blocked by: None (can start immediately)

**What it delivers:** A runnable local prototype that captures the cursor's monitor on explicit activation, identifies a selected English word, and displays its captured sentence and nearby dialogue block without calling an AI provider.

- [ ] Establish package identity and check English Windows OCR support and supported image dimensions; report missing prerequisites clearly.
- [ ] Capture/OCR once per explicit activation; do not freeze the displayed screen or add polling, click-time capture, or change detection.
- [ ] Map recognized word positions correctly across display scaling and monitor coordinates, including any image resizing required by OCR limits.
- [ ] Reconstruct the nearby text block and containing sentence from actual Disco Elysium dialogue; use the block when punctuation is unclear and never invent off-screen text.
- [ ] Keep captures local and exclude the prototype's own UI from capture.
- [ ] Measure OCR time against the one-second target and record recognition/context results from game dialogue.

## 03: Prove Plus-backed definitions and sentence translation

Type: prototype
Blocked by: None (can start immediately)

**What it delivers:** A runnable standalone prototype in which the user signs in officially with ChatGPT Plus, requests a contextual English word definition from sample source text, then requests its Vietnamese sentence translation.

- [ ] Implement official Sign in with ChatGPT and verify the granted permission for plan usage, following ADR 0001; do not substitute an API-key route or reuse another app's credentials.
- [ ] Discover models accessible to this connection and verify a completed real request; select a candidate using observed quality and latency rather than assumed entitlement.
- [ ] Display the word, part of speech, contextual English definition, and source sentence; request Vietnamese translation only when clicked.
- [ ] Exercise connection/token renewal and distinguish connection, permission, usage-limit, and inference failures; do not log credentials or source text as lookup history.
- [ ] Measure first-definition-text latency against the three-second target and record the account-access verdict and definition/translation examples.
- [ ] If plan-backed inference is unavailable, record the blocker for a design decision instead of expanding the full app around an unverified route.

## 04: Deliver direct lookup from game text to English definition

Type: task
Blocked by: 01, 02, 03

**What it delivers:** A manually launched app where Ctrl + Forward over an English word in Disco Elysium runs local monitor OCR and opens that word's contextual English definition overlay.

- [ ] Integrate the validated overlay, capture/context, and ChatGPT connection approaches, preserving the configurable-shortcut design even before the settings UI is added.
- [ ] Perform one monitor OCR pass per activation and route cursor-over-word activation directly to one definition overlay, without entering selection mode.
- [ ] Send only the selected word and nearby recognized text; display the word, part of speech, English definition, and captured source sentence.
- [ ] Show loading immediately, use the validated model, and measure the complete activation-to-first-text latency.
- [ ] Esc or an outside click dismisses a direct overlay; closing or replacing it prevents any late result from reopening or overwriting it.
- [ ] Display connection/provider failures with Retry and impose no Lexnip daily quota.

## 05: Deliver selection mode using the last OCR snapshot

Type: task
Blocked by: 04

**What it delivers:** Activating away from text enters selection mode, where the learner can click multiple words and receive definitions while the game keeps displaying normally.

- [ ] Reuse the activation's monitor OCR snapshot; clicking uses its word and context directly, without recapture, change detection, or validation.
- [ ] Intercept word and blank-space mouse clicks while selection mode is open so they cannot advance dialogue.
- [ ] Replace the definition immediately when another word is selected; late results cannot overwrite the latest selection.
- [ ] Ctrl + Forward explicitly refreshes OCR and applies the agreed cursor-over-word/direct versus cursor-away/selection routing again.
- [ ] Keep selection mode available after a definition or request failure; Esc closes selection and its definition overlay together.
- [ ] Verify that screen content may change while recognized positions remain unchanged until explicit refresh, and that Lexnip's overlays do not contaminate refreshed OCR.

## 06: Deliver on-demand Vietnamese sentence translation

Type: task
Blocked by: 04

**What it delivers:** A Translate sentence button beside the English definition translates the captured source sentence into Vietnamese in the same overlay.

- [ ] Translate the original English sentence containing the lookup target, using the captured dialogue block when punctuation is unclear.
- [ ] Issue no translation request until the button is clicked; keep the English definition and source text visible.
- [ ] Display translation loading, the Vietnamese result, and useful failure/Retry behavior without replacing the English definition.
- [ ] Bind translation requests to the lookup/overlay lifetime: switching words or closing the overlay prevents late translation results from appearing.
- [ ] Verify the action works for the shared definition overlay in both direct lookup and selection mode once both workflows are present; selection-mode integration is covered again by ticket 08.

## 07: Configure the shortcut and manage the ChatGPT connection

Type: task
Blocked by: 04

**What it delivers:** A tray-launched settings workflow that changes the activation shortcut, displays the current ChatGPT connection, and allows the user to reconnect or sign out.

- [ ] Launch manually into the system tray with settings and Quit; do not enable automatic startup.
- [ ] Default to Ctrl + mouse Forward and allow rebinding; applying a new binding updates activation behavior and stops consuming the previous binding.
- [ ] Preserve shortcut settings across launches without storing lookup history or screenshots.
- [ ] Display connection state and support sign-in/reconnection/sign-out; protect any retained credentials in local secure storage and keep credentials out of logs.
- [ ] Signing out clears the connection; requests fail visibly until the user reconnects, with no automatic change to a separately billed provider.
- [ ] Quit removes overlays and hooks and prevents pending requests from reopening UI.

## 08: Ship and verify the Disco Elysium v1 build

Type: task
Blocked by: 05, 06, 07

**What it delivers:** A reproducible local installation and launch path for the complete v1 workflow, demonstrated against actual Disco Elysium dialogue.

- [ ] Provide repeatable build, package-identity installation, and manual-launch instructions with explicit signing/development prerequisites; verify on the user's Windows setup.
- [ ] Demonstrate direct lookup, persistent selection mode, manual OCR refresh, English definitions, and on-demand Vietnamese translation in windowed/borderless Disco Elysium.
- [ ] Verify multi-monitor/display-scaling coordinates, shortcut consumption, blocked selection clicks, and game input restoration on Esc/Quit where applicable to the user's setup.
- [ ] Check rapid selection/closure during pending definition and translation requests, plus offline/provider-limit Retry behavior; use focused automated checks for request/state races and manual game checks for platform behavior.
- [ ] Record measured OCR/first-text latency and recognition quality, including any missed targets or material limitations; do not present feasibility targets as achieved without measurements.
- [ ] Confirm the build adds no Anki, saved vocabulary/history, offline dictionaries, phrase selection, OCR editing, continuous OCR, or exclusive-fullscreen requirement.

## Dependency graph

```mermaid
flowchart LR
  A[01 Overlay/input] --> D[04 Direct lookup]
  B[02 OCR/context] --> D
  C[03 ChatGPT Plus] --> D
  D --> E[05 Selection mode]
  D --> F[06 Sentence translation]
  D --> G[07 Settings/connection]
  E --> H[08 Install and verify v1]
  F --> H
  G --> H
```

The initial frontier is 01, 02, and 03. Tickets 05, 06, and 07 can be worked independently after 04. The translation and settings tickets do not require selection mode to begin; the final build verifies their integration with it.
