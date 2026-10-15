# 04: Give each lookup coherent paragraph context

Status: resolved
Type: task
Blocked by: 02
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** replay shows the correct complete text group for a selected word, with lines in reading order and separate columns/numbered choices kept apart.

**Blocking tickets:** [02: Recognize English screenshots with the tiny CPU pipeline](02-tiny-cpu-ocr.md)

## Acceptance criteria

- [x] Produce explicit spatial paragraph membership and reading order for horizontal English prose/dialogue, columns, numbered choices and ordinary wrapped paragraphs.
- [x] Snapshot context and selection-container group membership use the same explicit groups rather than independently applying the old consecutive-line heuristic.
- [x] Paragraph reconstruction preserves recognized source text and selected-occurrence spans. Repeated words resolve to the exact chosen occurrence; sentence punctuation does not truncate the group.
- [x] Existing controller/provider checks demonstrate that a word definition and requested sentence translation receive the same complete selected text group.
- [x] Annotated screenshot-to-snapshot tests verify complete context, group boundaries and reading order without tests that merely reproduce the grouping formula.

Dependency note: basic word/source spans exist in 02, so grouping does not require the precision refinement in 03. Integration in 05 requires both results.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.
- 2026-10-15 final review: Standards 0; Spec 1 P2 fixed. Three short wrapped prose columns were mistaken for table cells, truncating complete Context. Frozen two-line and three-line native images/independent annotations first failed with six/nine groups; the same pixels now form three complete paragraphs on CPU and actual DirectML. Table classification additionally requires vertically separated aligned rows using typical row glyph height, retaining supplied Explorer labels independently. All original 47 plus 15 new clicks pass per route, including direct/selection contexts and exact occurrences. Supported dev build, 142 integrated and 14 OCR checks pass; initial historical busy-cursor activation failure and the one passing 35-assertion rerun are both retained. [Evidence](../../../tests/ocr-corpus/review-fix/README.md).

## Answer

`OcrSnapshot.Groups` caches explicit spatial paragraphs. Membership searches compatible preceding lines in the same spatial column, independently of detector-result adjacency; numbered choices start new paragraphs and compact multi-column table rows retain separate cells. Each group freezes reading order, exact recognized text, bounds and reference-identity source-word offsets. Context, replay and selection containers consume those same groups; the compatibility `Blocks` projection does not recompute membership. Source geometry is unchanged.

The independently transcribed 2560 × 1440 `paragraphs.png` fixture and annotations were frozen before grouping changes. Baseline replay failed on interleaved columns; the unchanged final fourteen recognized lines now form five complete groups with eight exact selected occurrences. Wrapped numbered choices, variable line lengths, repeated words, multi-sentence punctuation, contraction and path text pass through the approved complete screenshot-to-snapshot boundary. Existing ordinary seven clicks and eight reported folder contexts/offsets remain exact. The existing one-pixel `.scratch` geometry failure belongs to ticket03.

Verification: supported `Build.ps1 -Development` succeeded with zero warnings/errors; 14 OCR-only checks and all 143 integrated assertions passed. Existing controller/provider checks verify identical full-group definition and requested translation samples in direct and selection modes. Native checks and package registration used the root-coordinated slot. The known unchanged activation cursor failure was not retuned or rerun. Before/after paragraph replay evidence is checked in under `tests/ocr-corpus/cpu/`.

