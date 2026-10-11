# 04: Deliver direct lookup from game text to English definition

Status: resolved
Type: task
Blocked by: 01, 02, 03

**What to build:** A manually launched app where Ctrl + Forward over an English word in Disco Elysium runs local monitor OCR and opens that word's contextual English definition overlay.

## Agent acceptance criteria

Verify the implementation with automated integration checks, controlled source text, and the platform/account approach proven by tickets 01–03. The complete workflow's physical game verification belongs to ticket 08; it is not a prerequisite for resolving this implementation ticket.

- [x] Integrate the validated overlay, capture/context, and ChatGPT connection approaches, preserving the configurable-shortcut design even before the settings UI is added.
- [x] Perform one monitor OCR pass per activation and route cursor-over-word activation directly to one definition overlay, without entering selection mode.
- [x] Send only the selected word and nearby recognized text; display the word, part of speech, English definition, and captured source sentence.
- [x] Show loading immediately, use the validated model, and instrument complete activation-to-first-text latency. Measure the integrated path with controlled text; ticket 08 records actual game measurements.
- [x] Esc or an outside click dismisses a direct overlay; closing or replacing it prevents any late result from reopening or overwriting it.
- [x] Display connection/provider failures with Retry and impose no Lexnip daily quota.

## Execution and completion

Agents implement the complete direct-lookup path, including request lifetime and failures. Use a controlled desktop text surface for an integrated smoke check and focused tests for capture-to-word-to-request routing, request cancellation, and failures. Reuse the verified native platform and secure account connection; an automated smoke check does not establish final game compatibility.

Resolve when the agent acceptance criteria pass, recording runnable instructions, verification evidence, and the direct-lookup game scenarios deferred to ticket 08. No routine human checkpoint is required. A failed feasibility assumption or fresh account consent requirement must be recorded and surfaced rather than bypassed.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized an attended 01–03 phase followed by autonomous implementation. Physical direct-lookup acceptance moves to ticket 08; product behavior and blockers remain unchanged. See [execution strategy](../implementation-strategy.md).

## Answer

Implemented the direct-lookup path in [Lexnip.App](../../../src/Lexnip.App/README.md): WinUI shell, native layered Win32 overlay and balanced hooks, linked tested local capture/OCR/context source, and the same dedicated official ChatGPT connection. The preserved prototype source is unchanged. The existing sparse family/application identity and `OverlayPrototype.exe` name are retained. `ActivationShortcut` supports configurable button/modifiers for ticket 07. Partial controller/immutable state, overlay and shell contracts allow tickets 05–07 to extend separate files.

Ctrl + Forward shows loading immediately, performs one monitor capture/OCR, and routes a word hit directly to one contextual definition. The request contains only its target, captured source sentence and nearby paragraph. GPT-6-Luna / none streams the meaning first, then validated typed fields render part of speech, applicable labels, synonyms, IPA and CEFR level alone. Esc and an outside left click dismiss; request generations and cancellation reject late captures, stream chunks and completions. Failure retains an open overlay with useful guidance and Retry of the captured request, without recapture or a local quota. Screen captures/source/answers are not stored.

**Agent evidence:** Release build, zero warnings/errors; 18 controller/input assertions pass. They cover routing/context privacy, away-from-text without inference, streaming meaning before metadata, request cancellation, stale capture/chunks/completion, failure and Retry, default chord consumption/pass-through, matched releases after rebinding and Esc. `scripts/lexnip.ps1 -AgentChecks` does not register identity or touch the real account. Ignored output reports contain named assertions.

The integrated packaged WinUI/native application completed its own controlled-text fixture and a **real** strict-schema definition at 12:57 PM Asia/Saigon on October 11, 2026, without new consent or sign-out:

| Measurement | Actual result |
| --- | --- |
| Monitor capture | 92.7 ms |
| Local OCR | 35.5 ms |
| Complete capture/OCR | 136.4 ms |
| Activation to first contextual meaning | 2865.7 ms |
| Completed result presented | 5025.8 ms |

One monitor pass, direct `detective` routing, validated fields/source rendering, visible shell restoration, own-UI exclusion, saved renewable plan account reuse and unchanged host/account identity passed. Outside-click dismissal and actual native Quit cleanup passed, with both hooks removed and the window destroyed. This single controlled run met the first-text target; it does not erase previously accepted provider variability/missed targets or establish game performance.

Two real integration findings were fixed before completion. Windows rejects changing a sparse package external location in place, so `identity.ps1` now reinstalls the **same signed identity** when needed, with the recorded previous location restored if installation fails. Diagnostic runs restored the original registered prototype location afterward. Separately, inherited host-app AppData virtualization hid the original dedicated Lexnip connection from the independently packaged app. Integration commit `a493b9a` moves the shared DPAPI/owner-only connection default to `%USERPROFILE%\.lexnip\connection`, migrates only its dedicated legacy Lexnip store without overwriting stable data, and retains encrypted rollback data. The coordinator validated the verified host/client/model/effort/plan in memory (booleans only), passed 68 connection regression assertions, and completed fresh real inference; this packaged smoke reused the same durable connection successfully. No unrelated app credentials were read.

Run from the integration checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -AgentChecks
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/lexnip.ps1 -Smoke
```

Build output contains `lexnip-diagnostics.log`, `agent-checks.txt`, and `integrated-smoke.txt`; logs record counters/timings/safe failure categories without credentials or game text. Real native smokes and identity relocation must be serialised across worktrees.

**Deferred to ticket 08:** physical Ctrl + Forward and matched mouse release in Disco Elysium, real dialogue target/context/definition quality, direct-overlay Esc/outside click behavior in game, live transparency at the user's scaling, failures, game input restoration and actual end-to-end game latency. Ticket 04 closes only its authorized agent criteria; ticket 08 and the overall spec remain unresolved.

