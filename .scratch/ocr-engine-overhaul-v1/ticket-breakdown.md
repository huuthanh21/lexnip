# Approved V1 OCR ticket breakdown

Approved and published as seven implementation tickets on 2026-10-14.
Parent: [approved spec](spec.md)
Prepared: 2026-10-14

The seven slices below are published as separate local tickets. Each includes a verifiable complete behavior, acceptance criteria, and only its direct blockers. The parent spec is unchanged; implementation has not started.

## 01: Replay native screenshots through the existing lookup pipeline

Published ticket: [01](issues/01-native-screenshot-replay.md)

Blocked by: None (can start immediately).

What it delivers: a saved screenshot can produce recognized words, clickable lookup targets, selected-occurrence offsets, and context through the same screenshot-to-snapshot boundary used for live capture. Existing Windows OCR supplies the baseline while the app's behavior remains intact.

- [ ] Separate native monitor pixel capture from engine-specific image preparation using the smallest necessary prefactor; preserve own-window exclusion, frozen native screenshot pixels, capture serialization, and the existing controller-facing capture contract.
- [ ] Extend explicit replay to report the complete snapshot behavior, including word bounds, lookup targets, paragraph/context output and requested click-point selections. Live and replay use the same recognition operation for a given engine and native source pixels.
- [ ] Assemble and annotate an initial 2K corpus of ordinary successes and available reported failures. Record exact dimensions from each image rather than hard-coding the meaning of 2K. Identify coverage gaps without claiming the missing real-game evidence already exists.
- [ ] Freeze expected target text, click points and text-group/context expectations before tuning. Retain separate evidence for missed words, wrong words, wrong selection and wrong context.
- [ ] Baseline replay is explicit and opt-in; ordinary diagnostics do not persist captured screenshots or source text. Preserve existing OCR/controller and activation checks while making the prefactor.

Why first: the shared boundary and fixtures make each subsequent replacement slice measurable without repeatedly launching a game, and keep the necessary prefactor independently verifiable.

## 02: Recognize English screenshots with the tiny CPU pipeline

Published ticket: [02](issues/02-tiny-cpu-ocr.md)

Blocked by: 01.

What it delivers: explicit replay of ordinary horizontal English screenshots produces real PP-OCRv6 text, basic alignment-derived word bounds, selectable targets, and a complete snapshot through the shared pipeline. Windows OCR remains available only as the comparison path; the production default is not switched in this ticket.

- [ ] Bundle pinned tiny detector and tiny recognizer ONNX weights with their matching configuration/dictionary, integrity checks and attribution. The CPU replay works offline using in-process C# ONNX Runtime, without Python or activation-time downloads.
- [ ] Detect the whole image using compatible CPU preparation and initial Lookupper settings, then rectify and recognize line crops from the original native pixels rather than the reduced detector image.
- [ ] Decode the public tiny recognizer's actual class probabilities with its matching blank/space conventions, preserving repeated letters separated by CTC blanks, source spans and time-step alignment.
- [ ] Return coherent immutable snapshots with basic English word boundaries derived from alignment, native source coordinates and ordinary single-group context. Simple fixtures can select a complete word and identify its correct source occurrence without substitute-font geometry.
- [ ] A replay attempt creates sessions only when invoked and releases sessions/temporary inference buffers on completion, failure or safe cancellation; no session pool or warm retention is introduced.
- [ ] Replay reports stage/model-load and total readiness timings, counts and execution path. Existing live lookup behavior still passes its checks.

Size boundary: this slice establishes the complete CPU screenshot-to-result path for ordinary horizontal text. Precision refinement, complex grouping and live promotion are subsequent slices, not separate unfinished detector-only or recognizer-only tickets.

## 03: Make difficult English words accurately selectable

Published ticket: [03](issues/03-precise-word-selection.md)

Blocked by: 02.

What it delivers: replay selects the intended English word in narrow gaps, compound tokens, decorative fonts and modestly tilted lines, with correctly mapped bounds and exact occurrence offsets.

- [ ] Preserve contractions, internally hyphenated words and individually selectable English components of paths/slash-separated tokens, while retaining original recognized punctuation in context.
- [ ] Carry alignment, character/source spans, padding, resizing, rectification and capture-origin transforms into final word geometry. Verify negative monitor coordinates and modestly tilted line crops through actual selected targets.
- [ ] Refine adjacent word boundaries from suitable screenshot pixel evidence; retain alignment-derived bounds when contrast or background texture makes refinement unreliable. No replacement-engine geometry uses an assumed font.
- [ ] Annotated clicks distinguish neighboring words and repeated occurrences in both direct-lookup and selection semantics. Bounds, highlight extents and selected-occurrence offsets remain coherent.
- [ ] Ordinary successes remain intact, and the shared replay verifies these behaviors from full input images rather than only mocked intermediate character runs.

## 04: Give each lookup coherent paragraph context

Published ticket: [04](issues/04-paragraph-context.md)

Blocked by: 02.

What it delivers: replay shows the correct complete text group for a selected word, with lines in reading order and separate columns/numbered choices kept apart.

- [ ] Produce explicit spatial paragraph membership and reading order for horizontal English prose/dialogue, columns, numbered choices and ordinary wrapped paragraphs.
- [ ] Snapshot context and selection-container group membership use the same explicit groups rather than independently applying the old consecutive-line heuristic.
- [ ] Paragraph reconstruction preserves recognized source text and selected-occurrence spans. Repeated words resolve to the exact chosen occurrence; sentence punctuation does not truncate the group.
- [ ] Existing controller/provider checks demonstrate that a word definition and requested sentence translation receive the same complete selected text group.
- [ ] Annotated screenshot-to-snapshot tests verify complete context, group boundaries and reading order without tests that merely reproduce the grouping formula.

Dependency note: basic word/source spans exist in 02, so grouping does not require the precision refinement in 03. Integration in 05 requires both results.

## 05: Activate the replacement OCR in Lexnip with strictly on-demand resources

Published ticket: [05](issues/05-on-demand-live-activation.md)

Blocked by: 03, 04.

What it delivers: activating Lexnip runs the replacement CPU pipeline, reveals the existing direct lookup or selection overlay from a frozen screenshot, and keeps OCR resources inactive between explicit requests.

- [ ] Replace the production Windows OCR route with the replacement snapshot path while preserving the existing lookup controller, provider contracts, own-window exclusion, original screenshot glyphs and overlay reveal/highlight behavior.
- [ ] App startup, idle tray/Settings use and time between activations perform no OCR capture, model preload, session construction, inference or OCR GPU initialization. Production activation does not depend on the Windows English OCR language pack.
- [ ] Scope inference resources to each explicit OCR operation; release them after success, error or safe cancellation. Keep only the active screenshot/snapshot for selection and release those on dismissal/replacement. Do not retain results or sessions for later activations.
- [ ] Hover, word selection, definition Retry with valid context and sentence translation reuse the snapshot without capture or inference. Explicit activation/refresh obtains one new screenshot; capture/OCR Retry remains an explicit attempt.
- [ ] Dismissal, rapid replacement and Quit cancel obsolete work, suppress late publication, perform safe cleanup before releasing serialization, and start no further stage after cancellation.
- [ ] Existing failure/Retry guidance and empty-result behavior work with the new pipeline. Add no OCR UI copy, controls, model settings or account interactions.
- [ ] Native activation/rendering and controller lifecycle checks verify end-to-end behavior, complemented by real resource observations after completion/cancellation. Record cold-start latency without introducing idle optimizations.

## 06: Use Lookupper's GPU configuration with bounded CPU fallback

Published ticket: [06](issues/06-gpu-and-cpu-fallback.md)

Blocked by: 05.

What it delivers: explicit activation uses the small detector and tiny recognizer on a compatible GPU, and an unavailable or failing GPU falls back to tiny CPU detection/recognition on the same screenshot.

- [ ] Bundle the pinned small detector and matching configuration. Enable DirectML only during an explicit OCR attempt, with required session options and serialized inference calls.
- [ ] Make the GPU small-detector/tiny-recognizer route the normal compatible-hardware path, beginning with Lookupper's documented GPU preparation settings verified against the user's 2K cases.
- [ ] Unavailable GPU or GPU initialization/inference failure triggers bounded CPU recovery using the tiny detector and tiny recognizer; do not repeatedly recreate GPU sessions or fall back to Windows OCR.
- [ ] CPU recovery rebuilds compatible preparation and transforms and publishes one coherent result from the same frozen frame, without recapturing or mixing inconsistent geometry across attempts.
- [ ] Verify actual selectable targets/context on both paths plus forced failure behavior. Do not assume differently sized CPU/GPU detectors produce identical outputs or confidences.
- [ ] GPU resources are released after the operation, including failure/cancellation, and idle behavior from 05 remains intact. Measure explicit activation while the game is running; cold-start delay does not authorize warm sessions or background work.

## 07: Deliver the offline overhaul and verify it in the game workflow

Published ticket: [07](issues/07-offline-release-and-game-acceptance.md)

Blocked by: 06.

What it delivers: a complete dev/release distribution can activate the new OCR locally with all assets present, and the user's reported 2K game failures have recorded replacement results and real-workflow acceptance.

- [ ] Supported build/deployment outputs contain the required weights, matching configs/dictionaries, native runtime assets, checksums and attribution. Preserve signed app identity, dev/release separation and existing deployment behavior.
- [ ] Verify startup and explicit OCR activation with network unavailable and without reliance on the Windows English OCR language pack. Missing/corrupt model assets and CPU failure follow existing safe failure/Retry behavior without downloads or new UI.
- [ ] Complete the annotated reported-failure and ordinary-success corpus, then record paired baseline/replacement evidence for recognition omissions/errors, clicked lookup targets, word geometry and complete context. Tune only in-scope model preparation/thresholds when necessary.
- [ ] Resolve the frozen reported-failure cases and preserve ordinary successes and deterministic behavior checks. Verify the user's actual game workflow before marking the overhaul successful; document unavailable acceptance evidence rather than fabricating it.
- [ ] Run the supported build, integrated app/activation, relevant OCR/selection/rendering and deployment checks. Use synthetic providers for app checks; preserve existing connection behavior without changing provider protocols.
- [ ] Record cold activation timings and peak resource use under game load, together with completion/dismissal resource-release evidence. Keep any deferred cold-start performance problem explicit without implementing preloading, pooling, caching or polling.
- [ ] The handed-off result uses the agreed model families and preserves English-only scope, existing lookup/translation/Settings behavior, local OCR privacy and strictly on-demand lifetime.

## Publication

The user approved the granularity and blocking edges on 2026-10-14. All seven tickets are published with Type: task and Status: ready-for-agent; unresolved blocking tickets still gate implementation.

Dependency graph: 01 → 02 → {03, 04} → 05 → 06 → 07.

[Index and frontier](map.md). The next implementation frontier is 01. This ticketing request does not itself start implementing it.

