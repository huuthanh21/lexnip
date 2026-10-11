# Lexnip implementation strategy

User-authorized on October 11, 2026. This changes execution and verification ownership, not v1 product behavior. All eight tickets are resolved; the user gave final acceptance of the prepared build on October 11, 2026. The v1 spec is complete.

Use [spec.md](spec.md) and [tickets.md](tickets.md) as the product and task-graph pointers. Follow the local tracker in [issue-tracker.md](../../docs/agents/issue-tracker.md). There are still eight tickets with the same dependency edges.

## 1. Start an attended implementation session with ticket 01

Have the agent check the development prerequisites and establish a Git baseline and a single integration branch if they do not already exist. Do not overwrite an existing checkout or commit credentials, generated captures, or build output. Keep the feasibility implementations on that integration branch so later worktrees inherit working code, not just research verdicts.

The agent builds the overlay/input prototype, installs necessary development tooling, runs its checks, and gives you an exact launch command and short test checklist. You open windowed/borderless Disco Elysium and test live transparency, Ctrl + Forward, click interception, scaling, and Esc/Quit restoration. The agent fixes failures and records the actual result and chosen overlay approach. Resolve 01 only after its acceptance criteria pass.

Suggested starting instruction:

> Implement only ticket 01 from .scratch/initial-design/tickets.md. I will attend the game checks. Read implementation-strategy.md, the spec, ticket, and repository instructions. Establish the integration branch and required tooling, build a runnable prototype, and complete agent checks before giving me a concise physical-game checklist. Record evidence and resolve the ticket only after my checks pass. Do not start tickets 04–08.

## 2. Continue with ticket 02 while you are present

The agent builds the local monitor capture/OCR prototype and instruments timing. You provide a live dialogue scene and check word positions, reconstructed sentence/block, recognition quality, and capture exclusion. Record actual measurements and any accepted limitations. Resolve 02 only after the game checks pass. Keep explicitly approved local fixtures available for later tests without adding production screenshot/history storage.

Suggested follow-up: "Continue with ticket 02 using the same integration branch. Prepare the prototype and checks, then walk me through its game acceptance."

## 3. Complete ticket 03 and prepare the unattended handoff

The agent implements the official connection prototype. You complete browser sign-in/consent and judge sample English definitions and Vietnamese translation. The agent verifies real account permission, a completed request, model access, latency, token renewal, and secure connection reuse in a fresh process. Preserve the same Lexnip application identity and secure local connection for later tickets; secrets stay outside Git and Markdown.

Suggested follow-up: "Continue with ticket 03. I will complete official sign-in and consent. Verify real inference and a reusable secure connection for the later implementation phase."

Before leaving, have the agent record each gate's verdict, reproducible commands, framework/model decisions, and evidence in its Answer and the map. All three tickets must be resolved and their working code integrated. Targets are measurements, not promises: explicitly record missed targets and obtain a decision on material failures. If a gate fails, fix it or revisit the affected decision before continuing.

## 4. Run implement-spec with an explicit scope override

Use the implement-spec skill for tickets 04–07 and agent preparation for 08. This overrides the skill's default objective of resolving the entire spec in one run. The coordinator implements 04 first, then may delegate 05, 06, and 07 in parallel on worktrees based on the integration branch. It merges their work, reviews the integrated change, fixes findings, and prepares the final runnable package and checklist under 08.

Copy this instruction when invoking the skill:

> Use $mattpocock-skills:implement-spec with .scratch/initial-design/spec.md and tickets.md. Read implementation-strategy.md first. Scope override: tickets 01–03 must already be resolved with actual feasibility evidence and code on the integration branch. Implement and resolve 04–07 using their agent acceptance criteria; then complete ticket 08's Agent preparation, review the integrated implementation, and fix findings before handing it off. Reuse the verified architecture, model, application identity, and secure connection. Do not ask for routine game checks during 04–07. Keep ticket 08 and the overall spec unresolved until I perform final acceptance. When the build and checklist are ready, record them and mark 08 ready-for-human. Report the integration branch, verified agent checks, and remaining checklist. Do not mark a PR ready as though all spec acceptance passed. If fresh consent or a failed feasibility assumption blocks work, prepare a specific handoff and continue independent unblocked work; do not invent access or bypass the gate.

Tickets 04–07 close on implementation and automated verification, with actual final game acceptance tracked in 08. Closing them does not claim the complete app works in Disco Elysium. Ticket 06 remains independent of 05; cross-feature selection/translation checks run during 08 preparation after both are merged.

## 5. Return for one final acceptance pass

Use the prepared build and numbered checklist from 08. Test the complete game workflow, physical rebinding, settings persistence, failures, and latency. Perform actual sign-out/reconnection last. Report observed failures; the agent fixes them and asks only for affected rechecks. Resolve 08 and mark the spec complete only after final acceptance passes. If a draft PR exists, the agent can then mark it ready according to the chosen workflow.

This is the remaining planned human step after the autonomous implementation run. A revoked/expired account grant or unexpected platform failure can still require earlier intervention; no workflow can guarantee consent will remain valid indefinitely.

## Tracker handoffs

- Claim work with Status: claimed before implementing it.
- While awaiting a human check in 01–03 or 08, record runnable instructions and pending criteria, use Status: ready-for-human, and keep the ticket unresolved.
- On verified completion, append an Answer, set Status: resolved, and update the map with the result and link. Only resolved blockers open dependent tickets.
- Never tick a human criterion from a mock result. Do not reopen a resolved feasibility gate merely to repeat its routine checks; reopen or record a blocker when new evidence actually invalidates its assumptions.

Current execution: 01–08 resolved. The user accepted the verified build/checklist: "It works fine. I'll give it a pass". Final acceptance passed and the v1 spec is complete; the execution plan above remains as the historical workflow.
