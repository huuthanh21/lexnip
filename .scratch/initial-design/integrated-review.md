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

One implementer fixed all findings in `258bff7`, merged as `b2b703b` on the integration branch. Definition Retry clears cancelled translation loading; native Retry regions are independent; English/source and Vietnamese text have separate overflow controls; target validation is shared by direct hits, selection hits and highlighting.

Meaningful red/green checks reproduced the stuck loading and overlapping native Retry defects. The final suite passes 76 assertions, including native scrolling to the final lines at a controlled 200% layout without taking focus. Native Settings verified its selected saved button; the suspected before-items initialization issue did not reproduce, and the changed initialization order is defensive. Failed-check reports now replace stale PASS output.

Both independent reviewers re-reviewed `439af7d...258bff7`: all prior findings addressed, no new concrete issue identified. The final signed bundle `b2b703b8cf6f77d66696e5e701fb4bf9ad14ea4e` passed its bundled checks and full real direct/selection translation smoke using the existing grant, with exactly two captures and four requests. The final smoke reports separate direct completion timing; earlier raw `completedMs=19853.7` represented the whole workflow and is retained with that caveat.

Closed findings: Standards 1/1 (worst original P3); Spec 3/3 (worst original P2). The user subsequently gave the final pass on October 11, 2026; [ticket 08's acceptance record](final-acceptance.md) records overall acceptance, and the v1 spec is complete. Detailed extra display configurations and new game timings were not reported.
