# 08: Ship and verify the Disco Elysium v1 build

Status: ready-for-agent
Type: task
Blocked by: 05, 06, 07

**What to build:** A reproducible local installation and launch path for the complete v1 workflow, demonstrated against actual Disco Elysium dialogue.

This is the consolidated final human checkpoint. Tickets 04–07 may be resolved on their agent acceptance criteria without claiming this final game pass. Agents prepare everything below before asking the user to return.

## Agent preparation

- [ ] Build the integrated application, verify the reproducible package/install/manual-launch path as far as tools permit, and document any remaining user action.
- [ ] Run automated cross-feature checks once 05, 06, and 07 are integrated: translation in both lookup modes, request cancellation, settings/connection lifecycle, and Quit cleanup. Review the implementation and fix findings before the human handoff.
- [ ] Supply a concise numbered game checklist covering every final acceptance criterion, the build revision, exact launch command, prerequisites, and instructions for reporting observed failures.
- [ ] Provide latency instrumentation and record agent check results separately from human results. Reuse the secure working connection; do not put secrets in the handoff or Git.

## Final acceptance criteria

- [ ] Provide repeatable build, package-identity installation, and manual-launch instructions with explicit signing/development prerequisites; verify on the user's Windows setup.
- [ ] Demonstrate direct lookup, persistent selection mode, manual OCR refresh, English definitions, and on-demand Vietnamese translation in windowed/borderless Disco Elysium.
- [ ] Verify multi-monitor/display-scaling coordinates, shortcut consumption, blocked selection clicks, and game input restoration on Esc/Quit where applicable to the user's setup.
- [ ] Verify repeated word and blank-space clicks do not advance dialogue; after dialogue changes, the captured word positions/context remain in use until Ctrl + Forward explicitly refreshes them. Verify refreshed OCR excludes Lexnip's overlays.
- [ ] Verify direct lookup closes on outside click/Esc, translation uses the original sentence or punctuation fallback, and translation is available in both direct and selection mode.
- [ ] Verify shortcut rebinding stops consuming the old binding, the new binding works physically, and settings persist across manual relaunch. Test actual sign-out/reconnection last, with user browser consent as needed, so it does not disrupt earlier checks.
- [ ] Check rapid selection/closure during pending definition and translation requests, plus offline/provider-limit Retry behavior; use focused automated checks for request/state races and manual game checks for platform behavior.
- [ ] Record measured OCR/first-text latency and recognition quality, including any missed targets or material limitations; do not present feasibility targets as achieved without measurements.
- [ ] Confirm the build adds no Anki, saved vocabulary/history, offline dictionaries, phrase selection, OCR editing, continuous OCR, or exclusive-fullscreen requirement.

## Execution and human checkpoint

Agents prepare the reproducible build/install path, automated checks, latency instrumentation, and a concise user-run game checklist. The user performs the final actual-game/physical-input pass and any installation action requiring their interaction. Record which checks passed and which remain pending before claiming the v1 game workflow verified.

When agent preparation is complete, record the build/checklist/evidence, set Status to ready-for-human, and leave this ticket unresolved with pending final criteria unchecked. After the user reports results, agents fix failures and request only the affected rechecks. Resolve only after final acceptance passes. Preparing the checklist does not complete the spec.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User authorized consolidating the 04–07 manual game checks here. This remains a mixed agent-preparation/human-acceptance ticket, not an unattended implementation ticket. See [execution strategy](../implementation-strategy.md).
