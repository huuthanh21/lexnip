# 03: Prove Plus-backed definitions and sentence translation

Status: ready-for-agent
Type: prototype
Blocked by: None (can start immediately)

**What to build:** A runnable standalone prototype in which the user signs in officially with ChatGPT Plus, requests a contextual English word definition from sample source text, then requests its Vietnamese sentence translation.

## Acceptance criteria

- [ ] Implement official Sign in with ChatGPT and verify the granted permission for plan usage, following ADR 0001; do not substitute an API-key route or reuse another app's credentials.
- [ ] Discover models accessible to this connection and verify a completed real request; select a candidate using observed quality and latency rather than assumed entitlement.
- [ ] Display the word, part of speech, contextual English definition, and source sentence; request Vietnamese translation only when clicked.
- [ ] Exercise connection/token renewal and distinguish connection, permission, usage-limit, and inference failures; do not log credentials or source text as lookup history.
- [ ] Measure first-definition-text latency against the three-second target and record the account-access verdict and definition/translation examples.
- [ ] If plan-backed inference is unavailable, record the blocker for a design decision instead of expanding the full app around an unverified route.
- [ ] Provide a reusable connection for subsequent implementation on this Windows user account, using secure local credential storage outside Git. Verify a fresh process can use or renew the connection without new consent while the grant remains valid; record the application identity and model choice without secrets. Do not rely on a token embedded in the prototype process.

## Execution and human checkpoint

Agents implement and test the sign-in/inference workflow with simulated callbacks and responses, and provide the runnable real-account check. The user completes official browser sign-in and consent. Agents may continue authorized inference checks after connection is established, but must not claim actual Plus permission, accessible models, or latency from mocks.

Complete the agent work and make the handoff runnable before requesting human validation. Keep unverified acceptance criteria unchecked; record implementation readiness separately from verification, and do not resolve a feasibility gate based on mocks or substitute desktop fixtures alone.

## Comments

- October 11, 2026: User approved the eight-ticket breakdown. Published to the local tracker with the approved blocking edges. Human checkpoints clarify execution responsibilities without changing ticket scope or dependencies.

- October 11, 2026: User will attend feasibility tickets 01–03. Follow [the execution strategy](../implementation-strategy.md). Preserve the Lexnip application identity and secure connection for tickets 04–07. Fresh consent cannot be guaranteed indefinitely; an expired or revoked grant is an explicit exception requiring a user handoff, not permission to borrow credentials or change providers.
