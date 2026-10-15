# 07: Deliver the offline overhaul and verify it in the game workflow

Status: needs-info
Type: task
Blocked by: 06
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** a complete dev/release distribution can activate the new OCR locally with all assets present, and the user's reported 2K game failures have recorded replacement results and real-workflow acceptance.

**Blocking tickets:** [06: Use Lookupper's GPU configuration with bounded CPU fallback](06-gpu-and-cpu-fallback.md)

## Acceptance criteria

- [x] Supported build/deployment outputs contain the required weights, matching configs/dictionaries, native runtime assets, checksums and attribution. Preserve signed app identity, dev/release separation and existing deployment behavior.
- [ ] Verify startup and explicit OCR activation with network unavailable and without reliance on the Windows English OCR language pack. Missing/corrupt model assets and CPU failure follow existing safe failure/Retry behavior without downloads or new UI.
- [x] Complete the annotated reported-failure and ordinary-success corpus, then record paired baseline/replacement evidence for recognition omissions/errors, clicked lookup targets, word geometry and complete context. Tune only in-scope model preparation/thresholds when necessary.
- [ ] Resolve the frozen reported-failure cases and preserve ordinary successes and deterministic behavior checks. Verify the user's actual game workflow before marking the overhaul successful; document unavailable acceptance evidence rather than fabricating it.
- [x] Run the supported build, integrated app/activation, relevant OCR/selection/rendering and deployment checks. Use synthetic providers for app checks; preserve existing connection behavior without changing provider protocols.
- [ ] Record cold activation timings and peak resource use under game load, together with completion/dismissal resource-release evidence. Keep any deferred cold-start performance problem explicit without implementing preloading, pooling, caching or polling.
- [x] The handed-off result uses the agreed model families and preserves English-only scope, existing lookup/translation/Settings behavior, local OCR privacy and strictly on-demand lifetime.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.
- 2026-10-15: Claimed from integration `f59bea2`; used implement-spec/TDD at the approved complete saved-image replay seam. Zero-capability AppContainer replay was red at StorageFile broker access; switching only explicit image/lifetime diagnostics to File.OpenRead adapted to the same decoder made restricted CPU/DirectML replay green. Production capture/inference remained unchanged.
- 2026-10-15 final review: Standards 0; Spec 1 P2 paragraph-context defect fixed with frozen two-/three-line, three-column screenshot regressions. All 62 annotated clicks pass on CPU and actual DirectML, preserving the supplied Explorer label contexts and existing geometry/choice cases. Supported dev build, 142 integrated and 14 OCR checks pass; one isolated native activation rerun passes 35 after the historical intermittent busy-cursor failure, with both reports preserved. Normal dev registration now points to the retained review-fix bundle; final stable dev/release builds are root-coordinated after integration. [Evidence](../../../tests/ocr-corpus/review-fix/README.md). Physical game/load, full native offline startup and absent-pack-machine evidence remain unavailable; 07 and the parent spec remain `needs-info`.

## Answer

Both supported dev/release bundles include all 17 model/configuration/dictionary/checksum/license/notice assets with exact fresh Git checkout bytes, plus pinned native runtimes and resources.pri. Existing sparse signing, identity, profile separation, deployment and providers are preserved. Obsolete production Windows English OCR prerequisites are corrected in app/installation docs; Windows remains an explicit comparison diagnostic.

Both copied bundles complete actual CPU and production DirectML OCR inside a zero-capability AppContainer after a standalone outbound-TCP probe fails with WSAEACCES 10013. Missing/corrupt weights fail without publishing a snapshot under the same restriction. Normal-process forced GPU failure followed by CPU integrity failure retains the existing OCR error/Retry path; no download or UI copy was added. The restricted copy does not receive user-profile access, so forced-fallback logging/full tray startup are not claimed under that sandbox. The host's existing English OCR pack was left installed; pack independence is supported by production routing and runtime module observations, not an absent-pack machine test.

The supplied Explorer image improves from Windows 5/8 selected folder labels and 4/8 exact label contexts to replacement 8/8 for both. All 47 controlled replacement clicks, bounds, direct/selection targets, full contexts and occurrences pass. Ten sequential fresh processes per route give Explorer total p50/p95: Windows 411/425ms, GPU 1805/1900ms, CPU 1491/1588ms, including load/cleanup. Actual sampled GPU lifetime peaks are 1,969,573,888 private bytes / 558,436,352 working set / 1,457,147,904 dedicated GPU bytes; final idle samples return to zero dedicated/shared GPU bytes. CPU peaks are 670,863,360 private / 583,139,328 working set, with no sampled process GPU instance. No sessions are retained between explicit operations.

Both channels build and pass ordinary/folder replay; final dev geometry/paragraph, 14 OCR, Settings smoke and 14 isolated deployment checks pass. Ticket06's unchanged-production 142 integrated/35 activation/native selection checks remain applicable; root also verified 111 synthetic connection checks. Daily installed release stayed running and untouched; no real provider requests or daily installation/registration were performed. Dev registration points to the retained 07 bundle pending normal relocation by root.

Full evidence and reproducible controlled offline commands: [tests/ocr-corpus/release](../../../tests/ocr-corpus/release/README.md).

**Remaining acceptance:** physical game workflow and game-running cold timings/resources are unavailable. The user supplied only Explorer and requested using that image; no further screenshots are requested and no game evidence is fabricated. Full-app startup with network unavailable and a machine without the Windows English OCR pack was not tested. These explicit gaps keep 07 at `needs-info`; available code/tooling and fixture delivery are complete. The three-second first-meaning goal cannot be established by offline file replay, and no warm-session optimization is authorized.
