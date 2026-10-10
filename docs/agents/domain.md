# Domain Docs

## Before exploring

Read root `GLOSSARY.md` and relevant decisions in `docs/adr/`.

If `GLOSSARY-MAP.md` exists, follow its pointers to relevant
context glossaries and check `src/<context>/docs/adr/` too.

When these files are absent, proceed silently.
The domain-modeling skill creates them as terms and decisions are resolved.

## Layout

This repository uses one context:
- `GLOSSARY.md` at the repository root.
- Architecture decision records in `docs/adr/`.

## Vocabulary and decisions

Use the glossary's defined terms in issues, proposals, hypotheses, and tests.
Reconsider unfamiliar terms; note real vocabulary gaps for domain-modeling.

Explicitly identify any proposal that contradicts an existing ADR,
including the ADR identifier and why the decision should be reopened.
