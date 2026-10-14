# 06: Use Lookupper's GPU configuration with bounded CPU fallback

Status: ready-for-agent
Type: task
Blocked by: 05
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** explicit activation uses the small detector and tiny recognizer on a compatible GPU, and an unavailable or failing GPU falls back to tiny CPU detection/recognition on the same screenshot.

**Blocking tickets:** [05: Activate the replacement OCR in Lexnip with strictly on-demand resources](05-on-demand-live-activation.md)

## Acceptance criteria

- [ ] Bundle the pinned small detector and matching configuration. Enable DirectML only during an explicit OCR attempt, with required session options and serialized inference calls.
- [ ] Make the GPU small-detector/tiny-recognizer route the normal compatible-hardware path, beginning with Lookupper's documented GPU preparation settings verified against the user's 2K cases.
- [ ] Unavailable GPU or GPU initialization/inference failure triggers bounded CPU recovery using the tiny detector and tiny recognizer; do not repeatedly recreate GPU sessions or fall back to Windows OCR.
- [ ] CPU recovery rebuilds compatible preparation and transforms and publishes one coherent result from the same frozen frame, without recapturing or mixing inconsistent geometry across attempts.
- [ ] Verify actual selectable targets/context on both paths plus forced failure behavior. Do not assume differently sized CPU/GPU detectors produce identical outputs or confidences.
- [ ] GPU resources are released after the operation, including failure/cancellation, and idle behavior from 05 remains intact. Measure explicit activation while the game is running; cold-start delay does not authorize warm sessions or background work.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

