# 06: Use Lookupper's GPU configuration with bounded CPU fallback

Status: resolved
Type: task
Blocked by: 05
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** explicit activation uses the small detector and tiny recognizer on a compatible GPU, and an unavailable or failing GPU falls back to tiny CPU detection/recognition on the same screenshot.

**Blocking tickets:** [05: Activate the replacement OCR in Lexnip with strictly on-demand resources](05-on-demand-live-activation.md)

## Acceptance criteria

- [x] Bundle the pinned small detector and matching configuration. Enable DirectML only during an explicit OCR attempt, with required session options and serialized inference calls.
- [x] Make the GPU small-detector/tiny-recognizer route the normal compatible-hardware path, beginning with Lookupper's documented GPU preparation settings verified against the user's 2K cases.
- [x] Unavailable GPU or GPU initialization/inference failure triggers bounded CPU recovery using the tiny detector and tiny recognizer; do not repeatedly recreate GPU sessions or fall back to Windows OCR.
- [x] CPU recovery rebuilds compatible preparation and transforms and publishes one coherent result from the same frozen frame, without recapturing or mixing inconsistent geometry across attempts.
- [x] Verify actual selectable targets/context on both paths plus forced failure behavior. Do not assume differently sized CPU/GPU detectors produce identical outputs or confidences.
- [ ] GPU resources are released after the operation, including failure/cancellation, and idle behavior from 05 remains intact. Measure explicit activation while the game is running; cold-start delay does not authorize warm sessions or background work.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.
- 2026-10-15: Claimed from integration `2987066`; used implement-spec and TDD at the already-approved complete screenshot and controller/native boundaries. GPU replay was red against the preceding CPU-only build and initially red at 1920 / 0.8 on frozen text/selection expectations. No new seam or annotation change was introduced.

## Answer

Production activation now attempts operation-scoped DirectML small detection/tiny recognition, memory patterns disabled, sequential execution and one synchronous Run per session. A recoverable initialization/inference error unwinds all GPU resources before one tiny CPU attempt rebuilt from the same original source object; Windows OCR is never a recovery path. Cancellation is excluded from recovery and checked after cleanup before any CPU stage. CPU failure still reaches the existing controller's Retry presentation. Safe timings include failed-attempt cleanup/recovery and final cleanup; logs contain only execution/model/stage/count/category metadata.

Actual Radeon RX 9060 XT execution was verified. The initial GPU 1920 / 0.8 settings omitted ordinary text and seven folder labels. Measured scale/threshold trials selected 2560 / upstream region 0.45; tiny CPU retains its previously measured 1920 / 0.4. A narrow trailing character's empty alignment slice now uses reliable neighboring text height rather than padded crop height. Contrast/border/density safeguards and common annotated physical bounds remain unchanged; only numeric provisional CPU-box equality is appropriately CPU-specific.

All 47 frozen clicks pass independently on GPU, CPU, forced unavailable-adapter initialization recovery, and real native inference-shape failure recovery. Complete fallback dimensions/lines/groups/targets/clicks match the CPU reference. Actual GPU/CPU/recovery lifetime runs cover idle construction, cancellation, subsequent fresh operations and empty output. Per-process GPU counters show hardware activity, temporary allocation and zero dedicated/shared GPU bytes over the final two-second idle interval; retained process memory/handles include CLR/native caches. Settings/tray load no native OCR runtime or capture. Supported development publish, 142 integrated assertions, 35 activation assertions, 14 OCR assertions, 14 deployment assertions, native live selection/cancellation/refresh/Quit and Settings smoke all pass.

Final Explorer file replay: 1864ms total (1770ms OCR), including model load 666ms and cleanup 109ms. Controlled native activation: 1443ms; refresh: 1358ms. Detailed frozen trial reports, full recovery coherence, cancellation/failure and resource/native evidence are in [tests/ocr-corpus/gpu](../../../tests/ocr-corpus/gpu/README.md).

Implementation and available fixture/resource acceptance are resolved, unlocking 07. The last criterion remains unchecked solely because **no game-running measurement is available**: the user supplied only File Explorer, and synthetic/native fixtures cannot establish game-load latency or physical game acceptance. That evidence remains explicitly required by 07; no warm sessions, preloading, game acceptance claim or new UI was added. The successfully relocated dev bundle is retained here until a subsequent bundle relocates registration safely.

