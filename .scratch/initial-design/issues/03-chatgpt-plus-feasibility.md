# 03: Prove Plus-backed definitions and sentence translation

Status: resolved
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable standalone prototype in which the user signs in officially with ChatGPT Plus, requests a contextual English word definition from sample source text, then requests its Vietnamese sentence translation.

## Acceptance criteria

- [x] Implement official Sign in with ChatGPT and verify the granted permission for plan usage, following ADR 0001; do not substitute an API-key route or reuse another app's credentials.
- [x] Discover models accessible to this connection and verify a completed real request; select a candidate using observed quality and latency rather than assumed entitlement.
- [x] Display the word, part of speech, contextual English definition, and source sentence; request Vietnamese translation only when clicked.
- [x] Exercise connection/token renewal and distinguish connection, permission, usage-limit, and inference failures; do not log credentials or source text as lookup history.
- [x] Measure first-definition-text latency against the three-second target and record the account-access verdict and definition/translation examples.
- [x] If plan-backed inference is unavailable, record the blocker for a design decision instead of expanding the full app around an unverified route.
- [x] Provide a reusable connection for subsequent implementation on this Windows user account, using secure local credential storage outside Git. Verify a fresh process can use or renew the connection without new consent while the grant remains valid; record the application identity and model choice without secrets. Do not rely on a token embedded in the prototype process.

## Execution and human checkpoint

Agents implement and test the sign-in/inference workflow with simulated callbacks and responses, and provide the runnable real-account check. The user completes official browser sign-in and consent. Agents may continue authorized inference checks after connection is established, but must not claim actual Plus permission, accessible models, or latency from mocks.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Comments

- October 11, 2026, 12:40 +07:00: The authorized automatic renewal/reuse check passed. Fresh process 20636 renewed at 12:40:19, saved changed access and rotating refresh tokens, and verified persisted identity, model/effort, plan scope and expiration metadata using boolean-only diagnostics. It completed a real structured definition. Independent fresh process 24436 then used the persisted replacement without renewal or browser consent and completed another structured definition. Release built with zero warnings/errors; all 65 regression assertions passed. Together with the recorded human acceptance, all criteria pass; resolved only ticket 03. Tickets 04–08 remain unstarted.

- October 11, 2026: User tested and accepted the richer Structured Outputs version: **“Content and delay are acceptable.”** Then requested removal of the Estimated label from CEFR; the card now displays the level alone, such as B2. The prompt still treats it as an estimate and supports null when uncertain. All **65 assertions**, visible-window smoke, completed real strict-schema requests and fresh-process reuse passed. Only actual renewal remains pending; its authorized 12:39 automatic follow-up is retained. The model split remains Luna / none for definitions and Sol / low for clicked translation.

- October 11, 2026: User refined the definition preference from a reference card and explicitly requested all text details: fuller contextual meaning, part of speech, usage labels, synonyms, IPA and an estimated CEFR level. The previous three-line plain-text prompt was too simple. Updating only ticket 03 to verify strict Structured Outputs on the existing plan connection and measure the richer response. Prior acceptance establishes the model split, but does not accept the newly changed content/latency; that affected checkpoint is reopened. Tickets 04–08 remain unstarted.

- October 11, 2026: User accepted the final model split and its quality/delay: **“This split is acceptable.”** GPT-6-Luna / `none` provides definitions; GPT-6.1-Sol / `low` provides clicked Vietnamese translation. The latest attended volition definition began at 2044.0 ms, inland at 4054.3 ms (missed the three-second target), and inland's Sol translation completed at 3508.1 ms. The user accepted this measured configuration; targets remain measurements, not guarantees. Only actual token renewal remains unverified. Keep the ticket unresolved until the authorized 12:39 automatic check passes.

- October 11, 2026: User reported “I feel like 6.1 Sol does better at translation.” The updated prototype uses **GPT-6-Luna / reasoning none for definitions** and **GPT-6.1-Sol / reasoning low for clicked translation**. Both were verified in the connected account's catalog. Definition-model changes are saved when selected, before the next lookup; the unchanged lookup path avoids catalog HTTP work. Release build, all 54 assertions and another visible-window smoke passed. The updated split's final human quality/delay acceptance remains pending.

- October 11, 2026: User rejected the initial delay (“Delay needs a fix”), then restricted the choice to GPT-6.1-Sol or GPT-6-Luna. Compared supported reasoning settings, put definition text first, and removed the repeated model-catalog lookup from each unchanged-model definition click. The current window uses `gpt-6-luna`, reasoning `none`; final user quality/delay acceptance is pending. Release build has zero warnings/errors and all **54 assertions pass**. Actual token renewal is scheduled for 12:39 +07:00, with the user's explicit authorization to check automatically and report. Tickets 04–08 remain unstarted.

- October 11, 2026: Prepared the standalone connection check window and reusable `src/Lexnip.Connection` module. Release build (zero warnings/errors), 49 synthetic assertions and a visible native-window smoke passed. Real consent, account/model access, inference, renewal/reuse and quality remain unverified. Runnable handoff: [connection prototype README](../../../prototypes/ConnectionPrototype/README.md).

- October 11, 2026: User authorized ticket 03 on `integration/initial-design` and will complete official sign-in/consent. Agent is preparing real inference and secure connection reuse/renewal checks. Tickets 04–08 remain unstarted. Existing untracked `.agents/` files are outside this ticket's changes.

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md). Preserve the Lexnip application identity and secure connection for tickets 04–07. Fresh consent cannot be guaranteed indefinitely; an expired or revoked grant is an explicit exception requiring a user handoff, not permission to borrow credentials or change providers.

## Initial agent preparation and evidence

The separate WPF feasibility window uses a reusable C# connection module; the verified game overlay remains WinUI 3/native Win32. Official dynamic registration uses app hint `Lexnip`, a persistent `urn:uuid:` host ID, random one-time state/nonce and PKCE S256, and a loopback `/auth/callback` listener started before the browser. The issued client ID is retained per verified subject/account; returning sign-in checks the same registration. OpenAI discovery/JWKS and a maintained JWT library validate signature, issuer, audience, expiration and nonce. The granted plan scope is checked separately from identity.

Credentials are encrypted with Windows DPAPI CurrentUser under `%USERPROFILE%\AppData\Local\Lexnip\Connection\accounts.dpapi`, outside Git/Markdown, with an owner-only protected directory ACL. Atomic writes and exclusive cross-process locking serialize rotating-token renewal. Host/client identity, scopes and expiry persist with the credentials. Tokens, authorization URLs, source text and provider response bodies are not logged. Real grant revocation is not part of preparation tests.

Release build: **zero warnings/errors**. **54 assertions passed** using isolated synthetic credentials/responses: callback/client/PKCE checks, signed identity rejection cases, secure persistence/ACL and lock serialization, exactly one concurrent refresh, rotating-token replacement, earliest renewal time and temporary/terminal renewal failures, account-specific model order/visibility, permission enforcement, translation on separate request, completed streaming, incomplete/late-limit/interrupted failures, and failure categories. Additional regression checks verify that unchanged model selection makes no catalog request, a supported reasoning setting is accepted, and unsupported settings are rejected. The native-window smoke verified a visible window, built-in sample source, sign-in controls and initially disabled translation, without sign-in/inference.

These synthetic checks establish implementation readiness. Actual entitlement, model access, completed inference, fresh-process reuse and user quality/delay acceptance were subsequently verified below; only real renewal remains pending.

## Real-account evidence before scheduled renewal

The user completed official sign-in/consent at 11:44:45 +07:00 on October 11, 2026. Signed identity validation succeeded and granted scopes enabled plan-backed inference and renewable access. The persisted application registration is `oaiapp_SBkseeexMPw4y6qNQek6yzvva`, app hint `Lexnip`, host ID `urn:uuid:d7815ff1-5efb-4ffa-b2c8-bb7f8d6b1ea4`. No API key or another app's credentials were used. Account email/subject and tokens are not recorded here.

The live model catalog exposed, in order: `gpt-6.1-sol`, `gpt-6-astra`, `gpt-6-sol`, `gpt-6-luna`, `gpt-5.6-sol`, `gpt-5.6-terra`, `gpt-5.6-luna`. The user permits GPT-6.1-Sol or GPT-6-Luna for the implementation and preferred Sol's translation quality. The accepted choice is **`gpt-6-luna` with reasoning `none` for definitions**, saved with the same secure connection, and **`gpt-6.1-sol` with reasoning `low` for clicked translation**. The reusable inference methods support per-request model/effort selection. The user explicitly accepted the revised split's quality/delay.

Initial real inference returned valid SSE frames without a Content-Type header. The prototype's MIME check incorrectly rejected them. Removed that check, retaining strict event parsing and required `response.completed`; the updated fixture covers missing MIME and all 49 assertions passed. The corrected window reused the saved connection without sign-in.

| Completed definition | First definition text (ms) | Completed (ms) |
| --- | --- | --- |
| Agent sample: volition | 2894.6 | 3642.2 |
| Agent sample: inland | 2903.9 | 3370.2 |
| Agent sample: empire | 2572.3 | 3077.7 |
| Attended window: volition | 3406.4 | 3853.3 |
| Fresh process: volition | 2973.2 | 3605.6 |

The three agent sample responses identified volition as a noun (conscious choice/will), inland as an adverb (toward the interior, away from the coast), and empire as a noun (territories/peoples under central rule). These are actual completed Responses results for the built-in synthetic source sentences, not game lookup history. The initial attended request missed the three-second first-definition target; the subsequent latency correction and final accepted choice are recorded below. No end-to-end game or OCR-plus-inference latency is claimed.

Fresh-process PID 5876 loaded the same encrypted credentials, fetched the live catalog and completed a real definition without new consent. This verifies secure connection reuse across processes. Access expires at 12:44:45 +07:00; the provider returned earliest refresh **12:38:43 +07:00**. The code respects that time. Real token refresh cannot yet be verified and remains pending; mocked refresh tests do not resolve that criterion.

### Latency correction and current candidate

The user rejected the initial latency. GPT-6.1-Sol at `low` reasoning began the three definitions in 2309.2–2948.4 ms, but the requested translation took 7741.9 ms to complete. GPT-6-Luna at `none` reasoning began definitions in 1949.2–2443.2 ms (completed in 2495.4–2982.0 ms); its requested translation began at 2970.9 ms and completed at 4335.4 ms. GPT-5.6-Luna was also measured, but the user explicitly rejected that model choice; it is not an accepted candidate.

The prototype previously fetched the live model catalog on every definition click before starting the definition timer. Model choice is now established during setup, and unchanged selection returns without another catalog HTTP request. The window's first-definition timer starts before selection preparation. Definitions stream their meaning before the remaining part-of-speech/word lines. Reasoning `none` is used only on models whose supported settings were verified; GPT-6.1-Sol uses `low`.

| Current GPT-6-Luna, reasoning none | First definition/text (ms) | Completed (ms) |
| --- | --- | --- |
| Attended updated window, volition (PID 23708) | 1996.1 | 2807.9 |
| Clicked Vietnamese translation, volition | 1801.1 | 2348.6 |
| Fresh process, volition (PID 5344) | 2207.1 | 2839.1 |

The updated attended definition met the three-second first-definition target. Fresh process 5344 reused the saved model/effort and encrypted connection without browser consent. Its completed definition was “The power to make a choice or act by one’s own will.” (noun). An actual GPT-6.1-Sol / low sample translation was “Chỉ bằng ý chí của mình, vị thám tử đã cưỡng lại thôi thúc muốn thú nhận.” Timing varies across real requests; these measurements do not establish end-to-end game/OCR latency or a guaranteed upper bound.

During attended model comparison, changing definition models still required catalog validation inside the next click: Sol first-definition time was 3407.8 ms and Luna 3197.8 ms, both missed targets including that preparation. The code now saves/validates an explicitly changed model during selection instead. The attended Sol translation completed at 3916.8 ms; the user judged Sol better at translation, so the revised window makes that model split explicit. The user subsequently accepted the revised split as recorded below.

The final attended window (PID 29376) recorded volition first definition at 2044.0 ms, completion at 2756.7 ms; inland first definition at 4054.3 ms, completion at 6054.4 ms; and the clicked inland translation with GPT-6.1-Sol / low first text at 2542.6 ms, completion at 3508.1 ms. Inland missed the three-second first-definition target even after catalog work was removed; this is recorded as real latency variability. The user then answered **“This split is acceptable”** to the quality-and-delay acceptance question for this configuration.

The user authorized a single automatic follow-up at 12:39 +07:00 on October 11, 2026 (`verify-lexnip-ticket-03-token-renewal`). It will require actual renewal and completed inference, then check another fresh process against the persisted replacement. Keep this ticket unresolved until that actual check passes; the current split's human quality/delay acceptance is complete.

### Richer definition and Structured Outputs revision

The user supplied a dictionary-card reference and requested all text details: fuller contextual meaning, part of speech, applicable usage labels, synonyms, IPA and CEFR. Updated the approved spec to carry this preference into later implementation. The user subsequently asked to display CEFR without an Estimated label and accepted that imperfect levels are sufficient.

The former format was prompted plain text with three labels. Definitions now send Responses `text.format` with `type: json_schema`, `strict: true`, seven required fields and `additionalProperties: false`: definition, word, partOfSpeech, usageLabels, synonyms, ipa and cefrLevel. IPA/CEFR allow null; label/synonym arrays are bounded. The reusable result includes typed `WordDefinition`. Completed data is validated before final rendering, including the expected target, required types, allowed CEFR values and field counts. Refusals, malformed data, partial streams and extra fields are failures. Translation remains a separate plain-text request with GPT-6.1-Sol / low.

Meaning is first in the schema. A provisional streaming decoder displays that value while the rest of the JSON arrives, handles escaped quotes and Unicode split across chunks, and never displays JSON syntax. Metadata/synonyms render after validated completion. The original sentence remains the captured sample source rather than being regenerated. The revised prompt asks for enough nuance to distinguish the sense and avoids redundant “here...” retelling.

Release: zero warnings/errors. **65 assertions pass**, including strict request configuration, separate plain-text translation, typed fields, nullable uncertain data, invalid CEFR/missing/extra fields, split streaming escapes and refusal handling. Visible-window smoke passed with four samples, including synthetic. The same saved registration and DPAPI connection completed strict-schema inference in fresh process 11680 without browser consent.

| Richer GPT-6-Luna / none response | First definition (ms) | Completed (ms) |
| --- | --- | --- |
| Agent probe: volition | 4486.8 | 6343.2 |
| Agent probe: inland | 2597.0 | 3858.7 |
| Agent probe: empire | 2174.5 | 3726.4 |
| Agent probe: synthetic | 2244.7 | 4105.9 |
| Fresh process, final schema: volition | 7755.6 | 9202.2 |
| Attended final window: volition | 2077.6 | 3348.8 |

The actual synthetic probe returned adjective, IPA `sɪnˈθɛtɪk`, B2, synonyms artificial/man-made, no irrelevant usage label, and a meaning describing fabric made using chemical/industrial processes rather than obtained directly from nature. The final-schema fresh-process volition definition was “The conscious power to choose or control one’s actions; ‘by sheer volition’ means through one’s own deliberate will, without being forced.” It returned noun, formal, IPA `vəˈlɪʃən`, C1 and synonyms will/choice/resolve. These are built-in synthetic examples, not lookup history. CEFR is model-estimated; only the level is displayed, per user preference.

First-definition misses at 4486.8 and 7755.6 ms are retained; no fixed latency guarantee or game/OCR end-to-end result is claimed. The final attended volition request began at 2077.6 ms and its separately clicked Sol translation completed at 3922.7 ms. The user answered **“Content and delay are acceptable”** to the richer-version check. That revised checkpoint passed; only actual scheduled token renewal remains pending.

Official references: [Structured Outputs and streaming](https://developers.openai.com/api/docs/guides/structured-outputs?api-mode=responses), [plan-route limitations](https://developers.openai.com/siwc/token-sharing-open-source/preview-limitations). Support on this account/route is established by completed real requests above, rather than inferred solely from generic API documentation.

### Runnable handoff

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Repos\lexnip\scripts\connection.ps1
```

Official sign-in, consent, human quality/delay acceptance and actual renewal/reuse are complete. Launching reuses the saved connection. Use `-PreferredModel gpt-6-luna -NoBuild` to reopen the built candidate, with GPT-6-Luna definitions and GPT-6.1-Sol clicked translation. No further human step is required for this gate. Full commands and limits are in the linked README. No ticket 04–08 work is included.

## Answer

**Passed: official ChatGPT plan-backed inference and a reusable secure Windows connection are feasible.** The user completed Lexnip's official consent, the granted scope enabled plan usage, and the live catalog and completed real requests verified the selected models. The user accepted the richer content and delay: “Content and delay are acceptable.”

Use **GPT-6-Luna with reasoning none for definitions**, strict Structured Outputs and validated typed fields; use **GPT-6.1-Sol with reasoning low for clicked Vietnamese sentence translation**. Include the fuller contextual meaning, part of speech, applicable usage labels, synonyms, IPA and CEFR. Display CEFR as the level alone, per the user's preference. Preserve the registered app `oaiapp_SBkseeexMPw4y6qNQek6yzvva` and host `urn:uuid:d7815ff1-5efb-4ffa-b2c8-bb7f8d6b1ea4`; encrypted credentials remain outside Git under the current Windows account.

The scheduled check ran after the provider's first allowed renewal time of 12:38:43 +07:00. Actual renewal succeeded at **12:40:19 +07:00 on October 11, 2026**. The check compared old/new tokens in memory and reread the encrypted store, logging only booleans: accessTokenReplaced, refreshTokenReplaced, identityPreserved, choicePreserved and metadataPersisted were all true. The replacement access expires at **13:40:19 +07:00** and its next earliest refresh is **13:34:18 +07:00**. No credential, hash, signed subject or account email was recorded.

| Final real check | Process | First definition (ms) | Completed (ms) | Result |
| --- | --- | --- | --- | --- |
| Actual renewal, persisted replacement, structured volition definition | 20636 | 3557.3 | 5143.7 | Passed; first-definition target missed |
| Independent process using the saved replacement, no renewal/consent | 24436 | 2449.7 | 4101.1 | Passed; first-definition target met |

Reproduction used `scripts/connection.ps1 -VerifyReuse -Renew` (rebuilt the check harness to verify actual token changes without exposing them), then `-VerifyReuse -NoBuild` in another fresh process, then `-Checks -NoBuild`. Release had zero warnings/errors and all **65 assertions passed**, including failure-category, atomic rotation/persistence and strict-format regressions. Both real requests reached completed Responses events and passed structured-field validation; partial streamed text was not treated as success.

Latency remains variable: the earlier richer requests included 4.49 and 7.76 second misses, and the final renewal-process request missed at 3.56 seconds. These are retained alongside the user's accepted quality/delay decision; this gate establishes feasibility, not a fixed upper bound or integrated game/OCR performance. Expiration or revocation can still require reauthorization. Tokens/source lookup history are not logged. Tickets 04–08 and the overall implementation remain unstarted/incomplete as applicable; this run stops after ticket 03.
