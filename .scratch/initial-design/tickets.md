# Lexnip v1 tickets

Approved and published on October 11, 2026. Execution ownership was revised with the user's authorization on the same date: attend 01–03, implement 04–07 autonomously, and consolidate final human acceptance in 08. All eight tickets are resolved on `integration/initial-design`. Feasibility passed with working code, 04–07 passed their agent criteria, and the user gave final acceptance of build `b2b703b8cf6f`: "It works fine. I'll give it a pass". The v1 spec is complete. Recorded measurements, missed latency targets and scope limits remain unchanged.

Follow the [step-by-step execution strategy and implement-spec prompt](implementation-strategy.md). Agents implement prototypes, workflows, instrumentation, and automated checks. Actual feasibility checks in 01–03 require the user. Tickets 04–07 close on agent acceptance criteria; 08 contains agent preparation and the complete final human game pass.

| Ticket | Blocked by | Human checkpoint |
| --- | --- | --- |
| [01: Prove the live game overlay and activation shortcut](issues/01-live-game-overlay.md) | None | Passed; resolved |
| [02: Prove monitor OCR and reconstruct lookup context](issues/02-monitor-ocr-context.md) | None | Passed; resolved |
| [03: Prove Plus-backed definitions and sentence translation](issues/03-chatgpt-plus-feasibility.md) | None | Passed, including actual renewal/reuse; resolved |
| [04: Deliver direct lookup from game text to English definition](issues/04-direct-lookup.md) | 01, 02, 03 | None routinely; game acceptance in 08 |
| [05: Deliver selection mode using the last OCR snapshot](issues/05-selection-mode.md) | 04 | None; game acceptance in 08 |
| [06: Deliver on-demand Vietnamese sentence translation](issues/06-sentence-translation.md) | 04 | None routinely; game acceptance in 08 |
| [07: Configure the shortcut and manage the ChatGPT connection](issues/07-settings-connection.md) | 04 | None routinely; physical rebinding/reconnection in 08 |
| [08: Ship and verify the Disco Elysium v1 build](issues/08-ship-verify-v1.md) | 05, 06, 07 | User gave final pass; resolved |

## Frontier

No open tickets remain. All 01–08 are resolved and integrated. Build `b2b703b8cf6f` passed 76 integrated checks, 68 isolated connection checks, native Settings lifecycle, real direct/selection inference and independent review/fix verification. The user accepted the final handoff on October 11, 2026. The [build and acceptance record](final-acceptance.md) retains the reproducible checklist and original measurements. The model split remains GPT-6-Luna / none for definitions and GPT-6.1-Sol / low for clicked translation.

04 starts after all three feasibility gates are verified and resolved. 05, 06, and 07 then become available; 08 requires all three of those workflows.

The scoped implement-spec run resolved 04–07 and prepared 08 for human acceptance. The subsequent user pass resolved 08 and completed the spec.

## Human handoff

Prepare a build, one-command launch, clear verification steps, and useful diagnostic output before asking the user to test. The user opens Disco Elysium, checks the physical mouse/game behavior, and completes official ChatGPT sign-in/consent. Record pending acceptance honestly and continue any independent unblocked agent work while a checkpoint waits.

Preserve the secure connection and application identity from 03 for the autonomous phase. Test sign-out with isolated test data so routine tests do not invalidate that connection. Fresh consent required by an expired/revoked grant is an exceptional handoff, not an omitted product requirement.

No native desktop control is exposed to the current chat, so do not assume an agent can operate the game here. Browser automation is a separate capability. Do not use another app's credentials to avoid the sign-in checkpoint.

## References

- [Approved specification](spec.md)
- [Approved breakdown and dependency graph](ticket-proposal.md)
- [Design notes and research](map.md)

