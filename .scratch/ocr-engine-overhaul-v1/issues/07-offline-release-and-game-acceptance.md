# 07: Deliver the offline overhaul and verify it in the game workflow

Status: ready-for-agent
Type: task
Blocked by: 06
Created: 2026-10-14
Parent: [V1 OCR engine overhaul](../spec.md)

**What to build:** a complete dev/release distribution can activate the new OCR locally with all assets present, and the user's reported 2K game failures have recorded replacement results and real-workflow acceptance.

**Blocking tickets:** [06: Use Lookupper's GPU configuration with bounded CPU fallback](06-gpu-and-cpu-fallback.md)

## Acceptance criteria

- [ ] Supported build/deployment outputs contain the required weights, matching configs/dictionaries, native runtime assets, checksums and attribution. Preserve signed app identity, dev/release separation and existing deployment behavior.
- [ ] Verify startup and explicit OCR activation with network unavailable and without reliance on the Windows English OCR language pack. Missing/corrupt model assets and CPU failure follow existing safe failure/Retry behavior without downloads or new UI.
- [ ] Complete the annotated reported-failure and ordinary-success corpus, then record paired baseline/replacement evidence for recognition omissions/errors, clicked lookup targets, word geometry and complete context. Tune only in-scope model preparation/thresholds when necessary.
- [ ] Resolve the frozen reported-failure cases and preserve ordinary successes and deterministic behavior checks. Verify the user's actual game workflow before marking the overhaul successful; document unavailable acceptance evidence rather than fabricating it.
- [ ] Run the supported build, integrated app/activation, relevant OCR/selection/rendering and deployment checks. Use synthetic providers for app checks; preserve existing connection behavior without changing provider protocols.
- [ ] Record cold activation timings and peak resource use under game load, together with completion/dismissal resource-release evidence. Keep any deferred cold-start performance problem explicit without implementing preloading, pooling, caching or polling.
- [ ] The handed-off result uses the agreed model families and preserves English-only scope, existing lookup/translation/Settings behavior, local OCR privacy and strictly on-demand lifetime.

## Comments

- 2026-10-14: Published after the user approved the seven-ticket breakdown and its blocking edges. Implementation has not started.

