# GPU and bounded CPU recovery evidence

Ticket 06, 2026-10-15, Windows x64, AMD Radeon RX 9060 XT, driver 32.0.32015.2008. Every replay uses the frozen native 2560 × 1440 images and previously annotated clicks. The only user-supplied image is File Explorer; game-load timing and physical game acceptance remain unavailable.

| Measured small GPU trial | Result |
| --- | --- |
| 1920 / region 0.8 | Three ordinary click/context failures; seven of eight folder labels omitted. |
| 1920 / upstream region 0.45 | Ordinary/paragraph expectations pass; `.artifacts` loses its period. All geometry selections/context pass, but two textured numeric CPU-baseline boxes differ. |
| 2560 / region 0.45, before height fix | Exact ordinary/folder text passes; `dist` is two pixels too tall at the top. |
| 2240 / region 0.45 | `src` omitted; other ordinary/folder expectations pass. |
| 2240 / region 0.4 | `src` remains omitted. This trial's report was overwritten by final replay; outcome was recorded during the run. |
| 2560 / region 0.45, final | All 47 annotated clicks, direct/selection targets, physical bounds, contexts and exact occurrences pass. |

The small detector sometimes includes a neighboring folder icon in a padded text region. One emitted narrow trailing character had no ink within its alignment slice; its original full-crop height inflated the word box. The final path uses reliable ink within the recognized text span to supply neighboring text height for that empty slice. Quiet-border, contrast and density safeguards remain unchanged. CPU remains 1920 / 0.4 and passes all 47 expectations, including its exact textured alignment baseline. Small-GPU boxes are checked against the same frozen physical bounds; they are not required to equal tiny-CPU detector quads numerically.

`final/` contains actual small/tiny DirectML reports. `cpu-reference/` contains tiny/tiny CPU reports. `fallback/` contains full CPU-reference, forced initialization and forced inference recovery reports: all 47 expectations pass, and full native/prepared dimensions, lines, groups, targets and clicks equal the standalone CPU operation. Initialization failure uses an invalid real DirectML adapter index; inference failure uses an actual native input shape mismatch after both GPU sessions are created. These configurations exist only in explicit diagnostics. Replay asserts the snapshot retains the very same native source object. Live capture has no forcepoint or recapture in recovery.

`failure-cleanup/` records pre-canceled, 50ms and 1200ms operations with no publishable result, plus an actual CPU asset integrity failure after a forced unavailable GPU. The deliberate damage affects only the explicit development diagnostic bundle and is restored in `finally`. Existing controller/native activation checks retain useful Retry guidance after OCR failure. Cancellation is excluded from the production recovery catch and checked again after GPU cleanup before CPU starts; timed observations do not establish a precise native cancellation stage.

`resources/` records actual screenshot-operation lifetimes on GPU, CPU and forced GPU-inference recovery. Startup construction loads no ONNX Runtime. Cancellation returns no snapshot; three subsequent fresh operations reproduce the target count; blank pixels return an empty snapshot. External Windows per-process GPU counters corroborate hardware execution (GPU engine activity, up to 1,459,245,056 dedicated bytes sampled during GPU sessions) and return to zero dedicated/shared bytes during the final two-second idle interval for both GPU and failed-GPU recovery. CPU has no per-process GPU counter instance. Resource sampling can miss short peaks; process memory/handles retain CLR/native caches and are not asserted to be zero. Sessions are operation-scoped, with no warm-session pool or future OCR work.

The final Explorer replay has OCR 1770ms / file-operation total 1864ms: model load 666ms, preparation 108ms, detection 150ms, recognition 566ms, geometry 126ms, grouping 20ms, lookup targets 21ms, cleanup 109ms. Cold ordinary GPU lifetime was 2235ms including 371ms cleanup; subsequent operation-scoped sessions varied around 2.6–2.8 seconds in that observation run. Native live fixture activation was 1443ms, refresh 1358ms. These are process/fixture measurements, not game-load or provider-latency evidence.

`native/` contains the successful supported 142 integrated assertions, 35 native activation assertions, 14 OCR assertions, Settings smoke and live selection smoke. Settings/tray startup loads no native OCR runtime or capture; live GPU snapshot reuse, refresh/own-window exclusion, dismissal/replacement/Quit cancellation and gate cleanup pass. Fourteen isolated deployment assertions also pass. The dev package was normally relocated to this worktree before these checks; installed release identity/provider data remain separate.

Reproduce sequentially after supported development build/registration:

```powershell
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/gpu" -Engine gpu -RequireReportedSuccess
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/gpu" -Engine gpu -Annotations "$PWD/tests/ocr-corpus/geometry-annotations.json"
& tests/ocr-corpus/check-paragraphs.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/gpu" -Engine gpu
& tests/ocr-corpus/check-fallback.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/fallback"
& tests/ocr-corpus/check-failure-cleanup.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/failure-cleanup"
& tests/ocr-corpus/observe-resources.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/resources" -Engine gpu
& tests/ocr-corpus/observe-resources.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/resources" -Engine auto -GpuFailure inference
```
