# 01: Replay native screenshots through the existing lookup pipeline

Status: resolved
Type: task
Blocked by: None (can start immediately)
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** a saved screenshot can produce recognized words, clickable lookup targets, selected-occurrence offsets, and context through the same screenshot-to-snapshot boundary used for live capture. Existing Windows OCR supplies the baseline while the app's behavior remains intact.

## Acceptance criteria

- [x] Separate native monitor pixel capture from engine-specific image preparation using the smallest necessary prefactor; preserve own-window exclusion, frozen native screenshot pixels, capture serialization, and the existing controller-facing capture contract.
- [x] Extend explicit replay to report the complete snapshot behavior, including word bounds, lookup targets, paragraph/context output and requested click-point selections. Live and replay use the same recognition operation for a given engine and native source pixels.
- [x] Assemble and annotate an initial 2K corpus of ordinary successes and available reported failures. Record exact dimensions from each image rather than hard-coding the meaning of 2K. Identify coverage gaps without claiming the missing real-game evidence already exists.
- [x] Freeze expected target text, click points and text-group/context expectations before tuning. Retain separate evidence for missed words, wrong words, wrong selection and wrong context.
- [x] Baseline replay is explicit and opt-in; ordinary diagnostics do not persist captured screenshots or source text. Preserve existing OCR/controller and activation checks while making the prefactor.

Why first: the shared boundary and fixtures make each subsequent replacement slice measurable without repeatedly launching a game, and keep the necessary prefactor independently verifiable.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.
## Answer

Implemented `MonitorOcr.CaptureNative` and a shared native BGRA screenshot-to-`OcrSnapshot` operation. Live capture keeps the same gate, own-window hiding/restoration and controller contract; file replay now uses identical GDI HALFTONE preparation and recognition. Compatibility capture helpers remain for native diagnostics.

Explicit `--ocr-image` writes a requested JSON report of dimensions, recognized words/bounds, text groups, lookup targets, context/occurrence offsets and requested native click selections. Normal diagnostics still contain no source text or screenshots.

Frozen corpus: [annotations and instructions](../../../tests/ocr-corpus/README.md), one controlled ordinary-success image and the user's actual reported File Explorer failure, both original 2560 × 1440 pixels. Windows baseline selects five of eight annotated folder labels, omits `dist`, `docs`, `src`, and loses the leading dot of `.scratch`. Full reports and separate omission/text/selection/context/occurrence/geometry outcomes are committed under `tests/ocr-corpus/baseline/`. No OCR tuning was performed.

Validation: supported development build passes; integrated agent checks pass all 142 assertions; OCR-only checks pass all 14 assertions; seven ordinary replay click expectations pass. `Build.ps1 -Development -AgentChecks` and `Run.ps1 -NoBuild -AgentChecks` exit with the unchanged activation assertion `Selection/0: revealing an activation replaces an inherited busy cursor without mouse movement`. Independently rebuilding the four changed C# files from unchanged `dd639874` reproduces that exact failure, establishing it as pre-existing in this environment. No unrelated overlay fix was made.

Real-game screenshots and gameplay evidence remain unavailable. The user's supplied screenshot is a desktop failure case, not game evidence; decorative fonts, textures, tilted lines, numbered choices and additional layouts remain corpus gaps for subsequent acceptance work. Resolution covers this initial replay/baseline slice only, not the overall overhaul or game acceptance.
