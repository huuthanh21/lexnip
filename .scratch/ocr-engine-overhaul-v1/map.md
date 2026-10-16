# V1 OCR overhaul map

## Notes

[Approved spec](spec.md). The user approved publication of these seven tickets on 2026-10-14. Tickets 01 through 06 are resolved. Ticket 07 implementation and available fixture delivery are complete; remaining acceptance is needs-info.

[07: Offline release and game acceptance](issues/07-offline-release-and-game-acceptance.md) is `needs-info` for physical game/load and unverified full-app offline/absent-pack environment evidence; no implementation ticket is unclaimed.

| Ticket | Blocked by |
| --- | --- |
| [01: Replay native screenshots through the existing lookup pipeline](issues/01-native-screenshot-replay.md) | None |
| [02: Recognize English screenshots with the tiny CPU pipeline](issues/02-tiny-cpu-ocr.md) | 01 |
| [03: Make difficult English words accurately selectable](issues/03-precise-word-selection.md) | 02 |
| [04: Give each lookup coherent paragraph context](issues/04-paragraph-context.md) | 02 |
| [05: Activate the replacement OCR in Lexnip with strictly on-demand resources](issues/05-on-demand-live-activation.md) | 03, 04 |
| [06: Use Lookupper's GPU configuration with bounded CPU fallback](issues/06-gpu-and-cpu-fallback.md) | 05 |
| [07: Deliver the offline overhaul and verify it in the game workflow](issues/07-offline-release-and-game-acceptance.md) | 06 |

Dependency order: 01 → 02 → {03, 04} → 05 → 06 → 07.

## Decisions-so-far

- Final review: Standards 0; Spec 1 P2 fixed in [04](issues/04-paragraph-context.md). Table membership now also requires vertical row-spacing evidence relative to typical glyph height, preserving complete short prose columns and supplied Explorer cells. Frozen two-/three-line regressions were red before tuning and pass all 15 new clicks on CPU/DirectML; all original 47 remain green. Supported dev build, 142 integrated, 14 OCR and isolated 35 native activation assertions pass; initial historical cursor failure and its passing rerun remain in Git history. [Evidence](../../tests/ocr-corpus/review-fix/README.md). Final stable channel builds are root-coordinated; [07](issues/07-offline-release-and-game-acceptance.md) stays `needs-info` for the existing unavailable acceptance evidence.

- [07 delivery complete; acceptance needs-info](issues/07-offline-release-and-game-acceptance.md): both supported bundles include exact Git checkout model/config/dictionary/attribution bytes and native runtimes. Copied dev/release CPU/DirectML replay succeeds under actual zero-capability network denial; missing/corrupt weights fail safely. Explorer improves Windows 5/8 labels (4/8 exact contexts) to 8/8; all 47 controlled checks pass. Cold Explorer GPU p50/p95 1805/1900ms, CPU 1491/1588ms; real process/GPU samples corroborate scoped release. Physical game/load, full native startup under denied network and absent-pack machine remain unverified. Dev registration remains at the retained 07 bundle until root relocation.

- [06 resolved](issues/06-gpu-and-cpu-fallback.md): actual Radeon DirectML small/tiny OCR is the normal operation-scoped path with one same-frame tiny CPU recovery after safe GPU cleanup. Frozen GPU trials select 2560 / 0.45; CPU retains 1920 / 0.4. All 47 GPU/CPU/forced-init/forced-inference clicks, contexts, exact occurrences and physical bounds pass; full recovery agrees with CPU reference. GPU/cancellation/recovery resources return to zero sampled dedicated/shared bytes during final idle; supported native/Settings/deployment checks pass. Final Explorer replay 1864ms including load/cleanup, controlled live 1443ms. Game-load evidence remains 07; dev registration now points to the retained 06 bundle.

- [05 resolved](issues/05-on-demand-live-activation.md): live activation now uses operation-scoped tiny CPU OCR, with no startup/tray/Settings OCR runtime load. Cancellation and Quit finish capture-gate cleanup before release; snapshots clear on dismissal/replacement. Timings include disposal and activation-to-ready. Supported 142 integrated, 35 activation, 14 OCR, 14 deployment checks and all 47 replay clicks pass; real synthetic live cancellation/replacement/Quit and Settings checks pass. Safe lifetime observations are in tests/ocr-corpus/lifetime; controlled cold live activation was 1407ms, refresh 685ms. Game/GPU evidence remains 06/07.

- [01 resolved](issues/01-native-screenshot-replay.md): live and explicit replay share native pixels → prepared image → full snapshot. Frozen 2560 × 1440 ordinary and reported-folder corpus records Windows omissions of dist/docs/src and the lost .scratch dot. Ordinary replay/142 integrated/14 OCR checks pass; activation cursor failure reproduces unchanged dd639874. No real-game evidence yet.
- [02 resolved](issues/02-tiny-cpu-ocr.md): bundled PP-OCRv6 tiny CPU models, integrity checks and real DB contours/perspective native crops produce alignment-based snapshots through explicit replay. Measured 1920 / region 0.4 replaces initial 1280 / 0.8 after frozen scale/threshold trials; all seven ordinary expectations and all eight reported folder selections/context/offsets pass. One-pixel `.scratch` bounds failure remains for 03, grouping for 04, live cleanup/resource observations for 05 and game/offline release evidence for 07. Production default remains Windows OCR. Development publish, 143 integrated, 14 OCR and 14 deployment checks pass; known baseline activation cursor assertion still fails.
- [03 resolved](issues/03-precise-word-selection.md): reliable crop pixels refine aligned English spans and adjacent gaps, preserving noisy/weak-evidence geometry and exact punctuation/context. Frozen 23-click geometry replay covers narrow repeated words, compounds, italic text, texture, 7-degree lines and negative origins; all original folder/ordinary expectations and ticket04 paragraphs pass. `.scratch` geometry is corrected. Supported merged development publish, integrated/native activation checks and 14 OCR checks pass. Historical geometry reports remain in Git history.
- [04 resolved](issues/04-paragraph-context.md): cached explicit spatial paragraphs replace consecutive-result membership and share exact source spans with Context, replay and selection containers. Frozen 2560 × 1440 column/wrapped-choice/paragraph replay passes five complete groups and eight selected occurrences; original ordinary and folder contexts/offsets remain exact. Supported development publish, 143 integrated and 14 OCR checks pass. Word geometry remains ticket03; real-game and idle/lifetime evidence remains later work.

- User approved the complete screenshot-to-snapshot test boundary plus existing app checks for activation, cancellation and no OCR work while idle.
- Start with Lookupper's documented English configuration: small GPU detector, tiny CPU fallback detector, tiny recognizer on both paths.
- Target the user's actual 2K capture dimensions. Models and inference resources are strictly on demand; cold-start optimization is deferred.
- The user approved the seven slices and their direct blocking edges. Preserve the parent spec and unrelated workspace work.

- Final stable workspace verification (2026-10-15, code revision `2f56b2e`): supported development build with integrated/native activation checks and release build pass, including the original preserved local UI edits. Settings smoke passes and dev registration is now `C:\Repos\lexnip\dist\Lexnip.Dev\app`. All 40 pinned model/attribution/native-runtime files across both outputs match delivery evidence; both generated resource indexes match their current compiler outputs. Stable CPU/GPU replay again passes the supplied folder/ordinary cases and both new three-column regressions. The review found 0 standards issues and 1 P2 spec issue, now fixed and rechecked. Remaining acceptance stays needs-info.

## Fog

- The user limited the reported-failure corpus to the supplied Explorer image. Physical game workflow and game-load evidence remain unavailable; no additional screenshots are requested or claimed.
- Actual GPU and resource release are observed in 06 fixtures; cold-start latency and GPU behavior under game load remain 07 verification work. Do not introduce idle preloading, session pooling or caching to address them without a later scope change.
