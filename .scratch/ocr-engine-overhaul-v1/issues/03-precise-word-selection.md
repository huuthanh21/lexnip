# 03: Make difficult English words accurately selectable

Status: ready-for-agent
Type: task
Blocked by: 02
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** replay selects the intended English word in narrow gaps, compound tokens, decorative fonts and modestly tilted lines, with correctly mapped bounds and exact occurrence offsets.

**Blocking tickets:** [02: Recognize English screenshots with the tiny CPU pipeline](02-tiny-cpu-ocr.md)

## Acceptance criteria

- [ ] Preserve contractions, internally hyphenated words and individually selectable English components of paths/slash-separated tokens, while retaining original recognized punctuation in context.
- [ ] Carry alignment, character/source spans, padding, resizing, rectification and capture-origin transforms into final word geometry. Verify negative monitor coordinates and modestly tilted line crops through actual selected targets.
- [ ] Refine adjacent word boundaries from suitable screenshot pixel evidence; retain alignment-derived bounds when contrast or background texture makes refinement unreliable. No replacement-engine geometry uses an assumed font.
- [ ] Annotated clicks distinguish neighboring words and repeated occurrences in both direct-lookup and selection semantics. Bounds, highlight extents and selected-occurrence offsets remain coherent.
- [ ] Ordinary successes remain intact, and the shared replay verifies these behaviors from full input images rather than only mocked intermediate character runs.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

