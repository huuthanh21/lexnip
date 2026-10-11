# 08: Ship and verify the Disco Elysium v1 build

Status: resolved
Type: task
Blocked by: 05, 06, 07

**What to build:** A reproducible local installation and launch path for the complete v1 workflow, demonstrated against actual Disco Elysium dialogue.

This is the consolidated final human checkpoint. Tickets 04–07 may be resolved on their agent acceptance criteria without claiming this final game pass. Agents prepare everything below before asking the user to return.

## Agent preparation

- [x] Build the integrated application, verify the reproducible package/install/manual-launch path as far as tools permit, and document any remaining user action.
- [x] Run automated cross-feature checks once 05, 06, and 07 are integrated: translation in both lookup modes, request cancellation, settings/connection lifecycle, and Quit cleanup. Review the implementation and fix findings before the human handoff.
- [x] Supply a concise numbered game checklist covering every final acceptance criterion, the build revision, exact launch command, prerequisites, and instructions for reporting observed failures.
- [x] Provide latency instrumentation and record agent check results separately from human results. Reuse the secure working connection; do not put secrets in the handoff or Git.

## Final acceptance criteria

Accepted by the user's overall final pass on October 11, 2026: "It works fine. I'll give it a pass". The checks below record that acceptance, not independently observed per-step results. The user supplied no additional monitor/scaling details or game timing measurements; previously recorded measurements and limitations remain unchanged.

- [x] Provide repeatable build, package-identity installation, and manual-launch instructions with explicit signing/development prerequisites; verify on the user's Windows setup.
- [x] Demonstrate direct lookup, persistent selection mode, manual OCR refresh, English definitions, and on-demand Vietnamese translation in windowed/borderless Disco Elysium.
- [x] Verify multi-monitor/display-scaling coordinates, shortcut consumption, blocked selection clicks, and game input restoration on Esc/Quit where applicable to the user's setup.
- [x] Verify repeated word and blank-space clicks do not advance dialogue; after dialogue changes, the captured word positions/context remain in use until Ctrl + Forward explicitly refreshes them. Verify refreshed OCR excludes Lexnip's overlays.
- [x] Verify direct lookup closes on outside click/Esc, translation uses the original sentence or punctuation fallback, and translation is available in both direct and selection mode.
- [x] Verify shortcut rebinding stops consuming the old binding, the new binding works physically, and settings persist across manual relaunch. Test actual sign-out/reconnection last, with user browser consent as needed, so it does not disrupt earlier checks.
- [x] Check rapid selection/closure during pending definition and translation requests, plus offline/provider-limit Retry behavior; use focused automated checks for request/state races and manual game checks for platform behavior.
- [x] Record measured OCR/first-text latency and recognition quality, including any missed targets or material limitations; do not present feasibility targets as achieved without measurements.
- [x] Confirm the build adds no Anki, saved vocabulary/history, offline dictionaries, phrase selection, OCR editing, continuous OCR, or exclusive-fullscreen requirement.

## Execution and human checkpoint

Agents prepare the reproducible build/install path, automated checks, latency instrumentation, and a concise user-run game checklist. The user performs the final actual-game/physical-input pass and any installation action requiring their interaction. Record which checks passed and which remain pending before claiming the v1 game workflow verified.

When agent preparation is complete, record the build/checklist/evidence, set Status to ready-for-human, and leave this ticket unresolved with pending final criteria unchecked. After the user reports results, agents fix failures and request only the affected rechecks. Resolve only after final acceptance passes. Preparing the checklist does not complete the spec.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized consolidating the 04–07 manual game checks here. This remains a mixed agent-preparation/human-acceptance ticket, not an unattended implementation ticket. See [execution strategy](../implementation-strategy.md).

- October 11, 2026: Agent preparation completed on `integration/initial-design`. Verified build `b2b703b8cf6f77d66696e5e701fb4bf9ad14ea4e` is in the permanent self-contained bundle `.artifacts/v1/b2b703b8cf6f`. Publish/signing, bundled offline launcher (76 assertions), signed identity relocation/launch and real direct/selection translation smoke passed. The secure connection harness passed 68 isolated assertions; native Settings/tray/Quit checks passed. Independent reviews found one Standards suggestion and three Spec defects; one implementer fixed them, added meaningful regression checks, and both reviewers verified the fixes. [Review record](../integrated-review.md).
- Final bundle fixture measurements: capture/OCR 143.0/119.7 ms; direct/selection first meaning 3186.1/2347.3 ms; clicked translations 5408.6/4166.0 ms. Direct first meaning missed the three-second target; provider latency varies. Same saved host/account, model choices and signed package family preserved without consent/sign-out. Agent evidence is separate from future game diagnostics.
- Set `Status: ready-for-human`; this ticket is **unresolved**. All final criteria remain unchecked. [Final acceptance handoff](../final-acceptance.md) contains the exact launch command, development/signing prerequisites, build revision, agent results, diagnostic locations and ten numbered game checks. Physical input, actual display setup, game recognition/latency and final sign-out/browser reconnection remain for the user. No PR was created or marked ready; the repository has no configured remote.
- Workspace cleanup: six managed worktrees are archived with evidence preserved at the root. The app's archive operation for `direct-lookup` was requested but the attachment remains active; archive completion is not confirmed. This does not affect the permanent bundle or its package registration. The root's pre-existing formatter change and `.agents/` files remain untouched.

- October 11, 2026: User reported "It works fine. I'll give it a pass" in response to the final build/checklist handoff. Recorded overall final human acceptance, resolved 08, and marked the v1 spec complete. No per-step results, extra display configurations or new latency numbers were supplied; none are invented. No further consent, sign-out or inference was initiated by the agent.

## Answer

Publication follow-up, October 11, 2026: at the user's request, consolidated V1 on `main`, cleaned merged branches and the remaining redundant checkout, and created the private `huuthanh21/lexnip` repository. All published history uses `huuthanh21 <ththanh.work@gmail.com>` as author and committer. Historical hashes map through [publication provenance](../../../docs/v1-publication.md); the accepted local executable and secure connection are preserved. The previously untouched local formatter preference and frontend design skill were included in cleanup, with 76 integrated and 68 isolated connection checks passing. Original history/local changes and removed-worktree diagnostic reports have local recovery backups.

Shipped and agent-verified build `b2b703b8cf6f77d66696e5e701fb4bf9ad14ea4e` on `integration/initial-design`, with the reproducible self-contained bundle and [recorded launch/checklist](../final-acceptance.md). 76 integrated checks, 68 isolated connection checks, native Settings/tray/Quit verification, real direct/selection definitions and clicked translations, and independent review/fix verification passed. The existing architecture, signed application identity, exact model split and protected connection were retained.

The user gave final acceptance on October 11, 2026: "It works fine. I'll give it a pass". This closes the consolidated human gate. All eight tickets are resolved and the v1 spec is complete. Provider latency remains variable; accepted measurements and missed targets stay in the evidence. The accepted executable revision is unchanged; this closure updates records and acceptance metadata only.
