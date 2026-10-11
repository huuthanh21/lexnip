# Ticket 03: official ChatGPT connection prototype

Retained standalone Windows check window for official ChatGPT sign-in, contextual English definitions and clicked Vietnamese sentence translation. The reusable C# module is in `src/Lexnip.Connection`; the verified game overlay remains WinUI 3/native Win32. This small WPF check window is separate from that overlay. V1 is complete and accepted; use the [root launcher](../../README.md) for the integrated app. The preparation chronology below is historical.

**Ticket 03 is resolved.** The authorized October 11 renewal check succeeded at 12:40:19 PM Asia/Saigon: both tokens changed and were persisted with the same identity, selected model/effort and plan permission. Another fresh process completed structured inference using the saved replacement without renewal or new consent. First-definition times were 3557.3 ms (missed target) and 2449.7 ms; all 65 regression assertions passed. The user already accepted the richer content and delay. The preparation chronology below retains earlier pending states and missed measurements.

## Launch and attended acceptance

From PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1
```

The local .NET 10 SDK from tickets 01–02 builds a self-contained executable. No new certificate trust or elevation is needed.

Add `-SignIn` to open the official browser flow immediately with the check window; otherwise click **Continue with ChatGPT** when ready.

The real account is already connected. The user permits GPT-6.1-Sol or GPT-6-Luna and preferred Sol's translation quality. The current candidate uses **GPT-6-Luna with reasoning `none` for definitions** and **GPT-6.1-Sol with reasoning `low` for clicked Vietnamese translation**. The model dropdown selects the definition model; translation's fixed candidate is labeled separately. Reopen the built candidate without another consent flow:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -PreferredModel gpt-6-luna -NoBuild
```

1. Click **Continue with ChatGPT**. Complete sign-in and Lexnip's plan-usage consent in the system browser. The official browser callback returns to `http://127.0.0.1:<available-port>/auth/callback`. Return to the check window; it should show validated plan permission, renewable access, and the current account's models. No API key is involved.
2. Select a discovered model and request the **volition** definition. Check the word, part of speech, fuller contextual meaning, usage labels, synonyms, IPA and CEFR where available, plus the displayed source sentence. No Vietnamese translation should appear yet. Note first-definition latency; the target is 3000 ms.
3. Click **Translate sentence** and judge the Vietnamese against the displayed sentence. Try **inland**, **empire** and **synthetic**, and compare a permitted model if quality or latency warrants it. These are explicit synthetic feasibility samples, not recorded game dialogue.
4. Leave the connection saved. The agent will verify renewal and another process's real inference using the same encrypted credentials, then record measurements and request your quality verdict. Closing the check window preserves the connection. Do not disconnect Lexnip in ChatGPT settings during this reuse check.

The sign-in attempt expires after ten minutes. Cancel or close the window to stop an operation. An unsuccessful attempt does not replace the active account. Returning sign-in reuses the issued client registration; **Add another ChatGPT account** creates a separate registration. Saved accounts have distinct client labels, even if their email matches.

## Reproduce agent checks and connection reuse

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -Checks
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -Smoke -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -VerifyReuse -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -VerifyReuse -Renew -NoBuild
```

Preparation passed **65 synthetic assertions** and a visible native-window smoke check; Release built with zero warnings/errors. Assertions cover state/PKCE/callback/client checks, signed identity validation, DPAPI/ACL persistence, serialized rotating-token replacement, earliest renewal time, temporary/terminal renewal failures, model visibility/order, permission enforcement, independent translation, completed streams and failures. They also verify unchanged selection skips a catalog request, supported reasoning settings, strict structured requests, typed/nullable fields, field validation, refusals and streaming escapes. Synthetic checks do not establish real account access, inference, renewal or quality.

Official consent, granted plan permission, the live seven-model catalog, completed real definitions/translation and fresh-process secure reuse have subsequently passed. Initial latency was rejected by the user. After correction, an attended GPT-6-Luna definition began at 1996.1 ms; a fresh process began its definition at 2207.1 ms and completed at 2839.1 ms. In the final split window, volition began at 2044.0 ms and inland at 4054.3 ms (a missed target); inland's clicked GPT-6.1-Sol translation completed at 3508.1 ms. The user explicitly accepted the split's quality and delay: “This split is acceptable.” Actual renewal is scheduled for 12:39 PM Asia/Saigon on October 11, 2026, after the provider's first allowed time of 12:38:43 PM. Only that check remains unverified; the ticket stays unresolved until it passes.

The user then requested richer definitions with all text details from the reference card. Strict Structured Outputs succeeded on this real plan connection for all four samples and in a fresh process. The final attended structured volition definition began at 2077.6 ms and completed at 3348.8 ms; its clicked Sol translation completed at 3922.7 ms. Earlier richer-definition requests missed the first-text target at 4486.8 and 7755.6 ms, recorded in the ticket. The user accepted the richer content and delay, then requested CEFR levels without an Estimated label. Only real renewal remains pending.

To compare a permitted candidate without changing the window's saved choice:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -Probe -CandidateModel gpt-6-luna -ReasoningEffort none -Translation -NoBuild
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1 -Probe -CandidateModel gpt-6.1-sol -ReasoningEffort low -Translation -NoBuild
```

These commands explicitly request four built-in definitions and one sentence translation, using the requested candidate for both in each comparison. Ordinary definition clicks never request translation automatically. The selected definition model and supported reasoning setting persist with the secure account connection. The prototype's translation candidate is GPT-6.1-Sol / low; later implementation can reuse the same module with that per-request override.

`-VerifyReuse` starts a separate process and completes a real definition from the saved account/model without browser consent. `-Renew` additionally requires an actual successful refresh before inference, respecting any returned earliest renewal time. If renewal is not yet allowed, the check remains pending until that time. No test revokes the user's working grant. Failed temporary requests preserve it; a terminal refresh failure clears unusable tokens while retaining the client/account registration for reauthorization.

The renewal harness rereads encrypted storage and verifies that access/refresh tokens changed and identity, model/effort, scope and returned expiry metadata persisted. It logs only boolean outcomes, never credentials or their hashes. The October 11 replacement access expires at 1:40:19 PM Asia/Saigon and cannot refresh before 1:34:18 PM. Normal inference renews when needed; rerunning a forced-renewal check before the next allowed time will report pending.

## Security and integration contract

The application hint is **Lexnip**. A persistent UUID host identifier is established before first authorization. The issued OpenAI client ID, verified subject and credentials stay associated per account. Identity validation uses a maintained JWT library, OpenAI discovery/JWKS, signature, exact issuer/audience, expiration and attempt nonce. Granted `chatgpt.tokens.use.direct` scope is required for inference; identity alone is insufficient.

The connection document lives at `%USERPROFILE%\AppData\Local\Lexnip\Connection\accounts.dpapi`, outside the repository. It is encrypted with Windows DPAPI CurrentUser, written atomically in a directory with an owner-only protected ACL. An exclusive lock serializes refresh/storage operations across processes. Refresh keeps the latest replacement access token, rotating refresh token, expiry and scopes together. The host ID and client/account mapping survive restarts. This stable path avoids inherited parent-package AppData virtualization encountered in ticket 02. Tokens never enter browser storage, logs, Markdown or command-line arguments. Authorization URLs, ID-token hints and provider response bodies are never logged.

Model discovery calls the connected account's `GET https://api.openai.com/v1/models`; only visible choices are shown in server order. Requests go to `POST https://api.openai.com/v1/responses`, with `store:false` and `stream:true`, and succeed only on `response.completed`. Partial, failed, incomplete and interrupted streams are failures. Permission, connection, usage-limit and inference errors have separate categories; no alternate billing route is used.

Diagnostics sit beside the executable under ignored `bin/`: `connection-diagnostics.log` records explicit metadata (client/host IDs, model list, sample index, timings, completion/request IDs and error category/code/status/body shape). It stores no credentials, account email, source text or response content. `last-check.txt` from fresh-process checks contains only the built-in synthetic sample's requested definition, intentionally available for the attended quality check; it is not lookup history. Screenshots and game text are never involved.

Definitions use strict Responses `text.format` JSON Schema with seven required fields and no extra properties. The reusable result exposes typed `WordDefinition`; optional IPA/CEFR can be null. The card shows CEFR alone (for example B2), as requested. Meaning comes first in the schema and streams before completion; remaining fields render after final validation. Translation stays plain text and runs only when clicked.

First-streamed-text and response-completion timings include credential preparation and network streaming. In the window, first-definition timing starts in the definition click handler before selection preparation and waits for the first nonempty decoded definition value, excluding JSON syntax. Unchanged selection makes no catalog HTTP request; discovery happens at setup or on an explicit reload/change. Explicit model changes are saved during selection, before lookup. Command-line probes start their timer immediately before inference, after catalog discovery. None includes OCR or exact display-presentation latency. First text is not a completed inference. Record both first text and completion, including missed targets.

## Official references

- [Registration and sign-in](https://developers.openai.com/siwc/token-sharing-open-source/sign-in)
- [Models and completed inference](https://developers.openai.com/siwc/token-sharing-open-source/models-and-inference)
- [Accounts, credential security and renewal](https://developers.openai.com/siwc/token-sharing-open-source/profiles-and-sessions)
- [Token lifetimes](https://developers.openai.com/siwc/token-sharing-open-source/token-reference)
- [Errors and recovery](https://developers.openai.com/siwc/token-sharing-open-source/errors-and-recovery)
- [Identity signature validation](https://developers.openai.com/siwc/website)
- [GPT-6-Luna supported reasoning settings](https://developers.openai.com/api/docs/models/gpt-6-luna)
- [GPT-6.1-Sol supported reasoning settings](https://developers.openai.com/api/docs/models/gpt-6.1-sol)
- [Structured Outputs](https://developers.openai.com/api/docs/guides/structured-outputs?api-mode=responses)

Official consent, completed inference, actual renewal, independent-process reuse and user quality/delay acceptance passed. See the final Answer in [ticket 03](../../.scratch/initial-design/issues/03-chatgpt-plus-feasibility.md).
