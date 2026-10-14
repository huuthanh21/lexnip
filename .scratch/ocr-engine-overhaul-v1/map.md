# V1 OCR overhaul map

## Notes

[Approved spec](spec.md). The user approved publication of these seven tickets on 2026-10-14. Ticket 01 is resolved; remaining blockers must be resolved before a ticket can be claimed.

The current frontier is [02: Recognize English screenshots with the tiny CPU pipeline](issues/02-tiny-cpu-ocr.md).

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

- [01 resolved](issues/01-native-screenshot-replay.md): live and explicit replay share native pixels → prepared image → full snapshot. Frozen 2560 × 1440 ordinary and reported-folder corpus records Windows omissions of dist/docs/src and the lost .scratch dot. Ordinary replay/142 integrated/14 OCR checks pass; activation cursor failure reproduces unchanged dd639874. No real-game evidence yet.

- User approved the complete screenshot-to-snapshot test boundary plus existing app checks for activation, cancellation and no OCR work while idle.
- Start with Lookupper's documented English configuration: small GPU detector, tiny CPU fallback detector, tiny recognizer on both paths.
- Target the user's actual 2K capture dimensions. Models and inference resources are strictly on demand; cold-start optimization is deferred.
- The user approved the seven slices and their direct blocking edges. Preserve the parent spec and unrelated workspace work.

## Fog

- Availability and annotation of the user's reported real-game failure images must be established during fixture/replay work and completed for game acceptance. Synthetic checks do not replace that evidence.
- Actual cold-start latency, resource release and GPU behavior under game load remain implementation verification work. Do not introduce idle preloading, session pooling or caching to address them without a later scope change.
