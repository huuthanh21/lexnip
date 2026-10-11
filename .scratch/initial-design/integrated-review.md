# Integrated implementation review

Reviewed `c6fcd56...439af7d` on `integration/initial-design`: the implementation after the verified feasibility baseline, excluding the user's uncommitted prototype formatter change and `.agents/` files. Standards and Spec were reviewed independently by Sol agents. The initial review dispatch hit a usage limit; both reviews completed after the user resumed work.

## Standards

No documented standards violations found. Lookup vocabulary and ADR 0001's ChatGPT-only approach are preserved. The tracker explicitly permits `claimed` and `resolved` during execution.

- **P3, Duplicated Code:** English lookup-target validation is repeated in direct lookup, selection hit testing and selection highlighting (`LookupController.cs`, `Selection.cs`). A future rule change could make these paths disagree. Extract one shared predicate. This is a judgment-based maintainability finding, not a demonstrated current functional defect.

## Spec

- **P2, cancelled translation remains loading after definition Retry:** `RetryAsync` advances the lookup generation and cancels translation while copying its loading state. Its late completion cannot publish; subsequent translation requests are rejected indefinitely. Ticket 06: "Display translation loading, the Vietnamese result, and useful failure/Retry behavior without replacing the English definition."
- **P2, simultaneous failures hide definition Retry:** translation Retry overlaps the definition Retry rectangle, paints last and handles clicks first. Definition Retry becomes inaccessible when both requests fail. Ticket 04: "Display connection/provider failures with Retry and impose no Lexnip daily quota."
- **P2, long text can become inaccessible:** panel height is capped by the monitor while text regions use fixed allocations with clipped wrapping and no overflow control. Long source blocks/translations and larger display scaling can lose content. Ticket 06: "Issue no translation request until the button is clicked; keep the English definition and source text visible."

No scope creep found. Final physical acceptance in ticket 08 remains intentionally pending. Settings' selected mouse button also needs native verification because `SelectedIndex` is assigned before the ComboBox items are populated.

Review totals: Standards 1 finding (worst P3); Spec 3 findings (worst P2).

## Fix verification

In progress: one implementer owns all findings, cross-feature regression checks and native integrated smoke. The final build/checklist will record the resulting revision and evidence before ticket 08 becomes ready-for-human.
