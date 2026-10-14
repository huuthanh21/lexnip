# 05: Activate the replacement OCR in Lexnip with strictly on-demand resources

Status: resolved
Type: task
Blocked by: 03, 04
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** activating Lexnip runs the replacement CPU pipeline, reveals the existing direct lookup or selection overlay from a frozen screenshot, and keeps OCR resources inactive between explicit requests.

**Blocking tickets:** [03: Make difficult English words accurately selectable](03-precise-word-selection.md), [04: Give each lookup coherent paragraph context](04-paragraph-context.md)

## Acceptance criteria

- [x] Replace the production Windows OCR route with the replacement snapshot path while preserving the existing lookup controller, provider contracts, own-window exclusion, original screenshot glyphs and overlay reveal/highlight behavior.
- [x] App startup, idle tray/Settings use and time between activations perform no OCR capture, model preload, session construction, inference or OCR GPU initialization. Production activation does not depend on the Windows English OCR language pack.
- [x] Scope inference resources to each explicit OCR operation; release them after success, error or safe cancellation. Keep only the active screenshot/snapshot for selection and release those on dismissal/replacement. Do not retain results or sessions for later activations.
- [x] Hover, word selection, definition Retry with valid context and sentence translation reuse the snapshot without capture or inference. Explicit activation/refresh obtains one new screenshot; capture/OCR Retry remains an explicit attempt.
- [x] Dismissal, rapid replacement and Quit cancel obsolete work, suppress late publication, perform safe cleanup before releasing serialization, and start no further stage after cancellation.
- [x] Existing failure/Retry guidance and empty-result behavior work with the new pipeline. Add no OCR UI copy, controls, model settings or account interactions.
- [x] Native activation/rendering and controller lifecycle checks verify end-to-end behavior, complemented by real resource observations after completion/cancellation. Record cold-start latency without introducing idle optimizations.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.


## Answer

Production activation now uses the same stateless PP-OCRv6 tiny CPU screenshot-to-snapshot operation as explicit replay. Native monitor capture, source pixels, own-window exclusion, spatial groups, alignment/pixel-refined targets and IMonitorCapture remain intact. The Windows recognizer is constructed only for explicit Windows comparison replay; startup/tray/Settings never invoke it or load models, ONNX Runtime, DirectML or OpenCV.

Sessions, run options, outputs and temporary OpenCV images are operation-scoped. Native Run cancellation uses RunOptions.Terminate with its registration disposed before the options; cancellation boundaries prevent subsequent stages, and native cleanup completes before the capture gate releases. Quit first cancels the controller, then waits for that gate before closing native resources. CleanupMs and OCR/total timings now include session disposal; activation-ready separately records total time from controller activation, including queue/gate time. No production monitoring or idle retention was introduced. Controller and native overlay snapshot references clear on dismissal, replacement and Quit.

Validation (2026-10-15):

- TDD red: native live selection assertion rejected the old Windows production route. Green: production CPU live selection passed frozen glyphs/dimming, hover/select reuse, explicit fresh capture and own-overlay exclusion using synthetic providers.
- Supported Build.ps1 -Development -AgentChecks passed; its reports contain 142 integrated and 35 native activation assertions. --ocr-checks passed all 14. check-deployment.ps1 passed all 14.
- All 47 frozen replay clicks passed: ordinary/reported folders (16), spatial paragraphs (8), geometry/negative-origin/tilt (23). All eight user-reported Explorer folder targets retain exact context/occurrences. No game screenshots were supplied or claimed accepted.
- Live CPU smoke additionally passed real cancellation on dismissal, rapid replacement, and controller Quit while capture/OCR was active, followed by gate cleanup and no late snapshot publication. Startup and repeated tray/Settings smoke made zero captures and loaded no ONNX Runtime, DirectML or OpenCV native module.
- Opt-in --ocr-lifetime-checks runs real full screenshot operations and records safe process observations. Pre-cancel, 50ms cancel and measured 342ms cancel returned no snapshot, with cleanup complete at 1.3ms, 183.7ms and 397.7ms respectively. Three fresh-session operations afterward reproduced the target count; a black screenshot produced empty groups/targets and retained native pixels.
- Observed live first activation 1407.1ms; refresh 685.4ms. Fresh-process file operation 761.5ms total, including 22.6ms cleanup; subsequent fresh-session operations 538.1–639.9ms. These are controlled desktop/fixture observations, not game-load latency. No warm sessions were retained.
- Process private memory was 12.2MB before operation, 196.6MB after first completion and 280.4MB after the repeated/canceled/empty operations plus explicit diagnostic GC. Handle/thread counts stabilized, and CPU time was unchanged over the diagnostic's 500ms idle observation. CLR/native allocator caches and diagnostic fixture retention prevent inferring zero retained process memory from session disposal. Timed cancellation does not prove a specific native stage was executing.

Safe observations and native smoke reports are committed in tests/ocr-corpus/lifetime/. Production logs include stage/model/path/count/timing metadata only; no screenshot, source text, provider request, UI control or account change was added. GPU fallback remains ticket 06; game and offline release acceptance remain ticket 07.