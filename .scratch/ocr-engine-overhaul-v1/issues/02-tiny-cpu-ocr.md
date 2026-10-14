# 02: Recognize English screenshots with the tiny CPU pipeline

Status: ready-for-agent
Type: task
Blocked by: 01
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** explicit replay of ordinary horizontal English screenshots produces real PP-OCRv6 text, basic alignment-derived word bounds, selectable targets, and a complete snapshot through the shared pipeline. Windows OCR remains available only as the comparison path; the production default is not switched in this ticket.

**Blocking tickets:** [01: Replay native screenshots through the existing lookup pipeline](01-native-screenshot-replay.md)

## Acceptance criteria

- [ ] Bundle pinned tiny detector and tiny recognizer ONNX weights with their matching configuration/dictionary, integrity checks and attribution. The CPU replay works offline using in-process C# ONNX Runtime, without Python or activation-time downloads.
- [ ] Detect the whole image using compatible CPU preparation and initial Lookupper settings, then rectify and recognize line crops from the original native pixels rather than the reduced detector image.
- [ ] Decode the public tiny recognizer's actual class probabilities with its matching blank/space conventions, preserving repeated letters separated by CTC blanks, source spans and time-step alignment.
- [ ] Return coherent immutable snapshots with basic English word boundaries derived from alignment, native source coordinates and ordinary single-group context. Simple fixtures can select a complete word and identify its correct source occurrence without substitute-font geometry.
- [ ] A replay attempt creates sessions only when invoked and releases sessions/temporary inference buffers on completion, failure or safe cancellation; no session pool or warm retention is introduced.
- [ ] Replay reports stage/model-load and total readiness timings, counts and execution path. Existing live lookup behavior still passes its checks.

Size boundary: this slice establishes the complete CPU screenshot-to-result path for ordinary horizontal text. Precision refinement, complex grouping and live promotion are subsequent slices, not separate unfinished detector-only or recognizer-only tickets.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

