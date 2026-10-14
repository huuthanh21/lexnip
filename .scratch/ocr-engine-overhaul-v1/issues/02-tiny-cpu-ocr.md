# 02: Recognize English screenshots with the tiny CPU pipeline

Status: resolved
Type: task
Blocked by: 01
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** explicit replay of ordinary horizontal English screenshots produces real PP-OCRv6 text, basic alignment-derived word bounds, selectable targets, and a complete snapshot through the shared pipeline. Windows OCR remains available only as the comparison path; the production default is not switched in this ticket.

**Blocking tickets:** [01: Replay native screenshots through the existing lookup pipeline](01-native-screenshot-replay.md)

## Acceptance criteria

- [x] Bundle pinned tiny detector and tiny recognizer ONNX weights with their matching configuration/dictionary, integrity checks and attribution. The CPU replay works offline using in-process C# ONNX Runtime, without Python or activation-time downloads.
- [x] Detect the whole image using compatible CPU preparation and initial Lookupper settings, then rectify and recognize line crops from the original native pixels rather than the reduced detector image.
- [x] Decode the public tiny recognizer's actual class probabilities with its matching blank/space conventions, preserving repeated letters separated by CTC blanks, source spans and time-step alignment.
- [x] Return coherent immutable snapshots with basic English word boundaries derived from alignment, native source coordinates and ordinary single-group context. Simple fixtures can select a complete word and identify its correct source occurrence without substitute-font geometry.
- [x] A replay attempt creates sessions only when invoked and releases sessions/temporary inference buffers on completion, failure or safe cancellation; no session pool or warm retention is introduced.
- [x] Replay reports stage/model-load and total readiness timings, counts and execution path. Existing live lookup behavior still passes its checks.

Size boundary: this slice establishes the complete CPU screenshot-to-result path for ordinary horizontal text. Precision refinement, complex grouping and live promotion are subsequent slices, not separate unfinished detector-only or recognizer-only tickets.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.
- 2026-10-15: Completed the CPU replay slice on the approved screenshot-to-snapshot seam. Initial detector settings were measured on the frozen corpus before tuning; expectations and images were preserved.

## Answer

`PaddleOcr.RecognizeAsync` implements the complete in-process native BGRA pixels to immutable snapshot path. It validates bundled pinned tiny detector/recognizer/configuration/dictionary hashes, uses ONNX Runtime DirectML 1.24.4 on its CPU provider, and preserves matching BGR preprocessing and all 6906 recognizer Softmax classes. OpenCV supplies actual DB contours, minimum-area quadrilaterals and native perspective crops; Clipper2 supplies rounded polygon expansion. CTC decoding retains blank resets, emitted character source spans, timestep positions, probabilities and projected native quadrilaterals. Compound lookup targets use this alignment rather than a substitute font. Model provenance and licenses are in `Assets/Ocr`; supported project publishing copies all assets and required native libraries.

Both sessions, run options, inference outputs and crop matrices are scoped to one explicit operation. Cancellation requests native Run termination and prevents later stages; disposal occurs after Run returns. The CPU operation has no model download, Python dependency, network request, session pool or warm cache. Process/resource observations under live activation and network-unavailable release verification remain tickets 05/07. Reported TotalMs currently ends immediately before operation-scoped Dispose; the live readiness gate should include final cleanup in ticket 05.

Explicit replay now accepts `--engine windows|cpu`; live production remains Windows OCR for this slice. Initial CPU 1280 / region 0.8 retained only two ordinary regions and selected 2/8 folder labels. Raising scale alone to 1920 / 0.8 retained two different ordinary regions and selected 0/8 folder labels. At 1280 / upstream 0.4 all four ordinary regions and eight targets survived, but two trailing periods and the `.artifacts` leading period were lost. Measured 1920 / 0.4 passes all seven ordinary click/text/context/occurrence expectations and selects all eight reported labels with exact label contexts and offsets. Bitmap 0.2 and recognition 0.65 remain unchanged; no recognized text correction is used. `.scratch` is bounded at [196,217,240,236], one pixel above its annotation; ticket 03 retains that precision failure. Complex spatial grouping remains ticket 04.

Final reported screenshot: 153 detected regions, 127 accepted recognized regions. Stage times in milliseconds: model load 179.64, preparation 121.30, detection 495.05, recognition/decoding 816.41, geometry 200.77, grouping 5.47, target preparation 37.75; reported total 2002.86. Ordinary reported total 2495.53. Opt-in outputs and exact failure flags are frozen in `tests/ocr-corpus/cpu/`. These are explicit cold process replays, not game-load latency or resource-release measurements.

Validation: supported development build/publish passed; CPU frozen ordinary replay passed; 14 OCR-only and 14 isolated deployment checks passed. All 143 main integrated assertions passed. The subsequent activation suite fails at the known unchanged `Selection/0` inherited busy cursor assertion, already reproduced at baseline dd639874 in ticket 01; no unrelated cursor change is included. Published `DirectML.dll` bytes match the pinned dependency, and all four required native libraries are present. Deliberate dictionary corruption was rejected by the integrity check and the published dictionary was restored.

