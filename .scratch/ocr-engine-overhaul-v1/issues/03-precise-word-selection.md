# 03: Make difficult English words accurately selectable

Status: resolved
Type: task
Blocked by: 02
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** replay selects the intended English word in narrow gaps, compound tokens, decorative fonts and modestly tilted lines, with correctly mapped bounds and exact occurrence offsets.

**Blocking tickets:** [02: Recognize English screenshots with the tiny CPU pipeline](02-tiny-cpu-ocr.md)

## Acceptance criteria

- [x] Preserve contractions, internally hyphenated words and individually selectable English components of paths/slash-separated tokens, while retaining original recognized punctuation in context.
- [x] Carry alignment, character/source spans, padding, resizing, rectification and capture-origin transforms into final word geometry. Verify negative monitor coordinates and modestly tilted line crops through actual selected targets.
- [x] Refine adjacent word boundaries from suitable screenshot pixel evidence; retain alignment-derived bounds when contrast or background texture makes refinement unreliable. No replacement-engine geometry uses an assumed font.
- [x] Annotated clicks distinguish neighboring words and repeated occurrences in both direct-lookup and selection semantics. Bounds, highlight extents and selected-occurrence offsets remain coherent.
- [x] Ordinary successes remain intact, and the shared replay verifies these behaviors from full input images rather than only mocked intermediate character runs.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

## Answer

Reliable high-contrast crop pixels now refine CTC character extents and adjacent word gaps before projecting corners into native desktop coordinates. Quiet padding and strong contrast are required; textured/weak evidence retains alignment geometry. Outer glyph refinement stops at a neighboring quiet gap so folder icons inside detector padding cannot become a word highlight. English targets use their exact alignment spans, including punctuation-wrapped tokens and slash/path components; complete recognized tokens remain untouched in context. The replacement path uses no substitute font.

The frozen `geometry.png` and `geometry-annotations.json` exercise 23 direct/selection clicks across repeated narrow words, punctuation, contractions, internal hyphens, paths, Georgia italic text, a textured background, a 7-degree rectified line and a negative monitor origin. Initial click/bound annotation corrections came from inspecting the original native pixels before boundary tuning: two clicks had landed in whitespace, and outward-rounded bounds needed a small physical margin. The textured `Soft`/`textured` bounds remain exactly equal to the ticket02 alignment-only replay; the historical raw baseline remains in Git history, and the expected bounds remain in the annotations.

Red/green evidence: the strict folder checker first failed the existing `.scratch` geometry annotation. The first new geometry replay exposed clipped boundary glyphs and a punctuation-inclusive `wait` highlight; the added origin case also initially failed because replay had no capture-origin option. After refinement, aligned target spans and `--origin`, all 23 geometry clicks and every original ordinary/reported-folder click pass exact word, complete context, occurrence offsets and bounds. `.scratch` now highlights `(202,222)-(239,233)`, retains source `.scratch` and offset 1. Combined ticket04 paragraph replay retains all five groups/eight occurrences.

Validation on the merged ticket04 implementation: supported `Build.ps1 -Development -AgentChecks` passes (143 integrated report checks and 36 activation report checks, zero failures), OCR-only checks pass 14/14, and all three complete CPU replay manifests pass. The previously observed baseline cursor failure did not reproduce on this run. Historical final opt-in replay reports remain in Git history. Native selected-highlight checks preserve actual source glyphs and exact repeated occurrences. Production still uses Windows OCR until ticket05; live OCR lifetime, GPU execution and final game acceptance remain later tickets.
