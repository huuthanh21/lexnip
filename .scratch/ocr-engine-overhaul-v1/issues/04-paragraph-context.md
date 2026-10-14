# 04: Give each lookup coherent paragraph context

Status: ready-for-agent
Type: task
Blocked by: 02
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** replay shows the correct complete text group for a selected word, with lines in reading order and separate columns/numbered choices kept apart.

**Blocking tickets:** [02: Recognize English screenshots with the tiny CPU pipeline](02-tiny-cpu-ocr.md)

## Acceptance criteria

- [ ] Produce explicit spatial paragraph membership and reading order for horizontal English prose/dialogue, columns, numbered choices and ordinary wrapped paragraphs.
- [ ] Snapshot context and selection-container group membership use the same explicit groups rather than independently applying the old consecutive-line heuristic.
- [ ] Paragraph reconstruction preserves recognized source text and selected-occurrence spans. Repeated words resolve to the exact chosen occurrence; sentence punctuation does not truncate the group.
- [ ] Existing controller/provider checks demonstrate that a word definition and requested sentence translation receive the same complete selected text group.
- [ ] Annotated screenshot-to-snapshot tests verify complete context, group boundaries and reading order without tests that merely reproduce the grouping formula.

Dependency note: basic word/source spans exist in 02, so grouping does not require the precision refinement in 03. Integration in 05 requires both results.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

