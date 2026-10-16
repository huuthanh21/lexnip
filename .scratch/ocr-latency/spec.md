# OCR latency follow-up

Status: resolved

The user approved the recommendation on 2026-10-15 after supplying
`C:/Repos/rea/analysis/lookupper/Lookupper-OCR-Latency-Research.md`.

- Batch recognition within each explicit operation and return compact CTC
  indices/probabilities instead of reading all 6906 probabilities per timestep.
- Preserve model weights, native crop geometry, detector resolutions/thresholds,
  exact selected occurrences, punctuation and complete paragraph context.
- Split model-load timing into integrity, metadata, runtime/provider setup and
  detector/recognizer construction; benchmark complete operation including cleanup.
- Direct lookup may recognize a conservative cursor-related group first; use
  full recognition for off-text activation, uncertain layouts, or unusable target.
  Reuse the same capture/detection/sessions for the bounded recognition fallback.
- Continue to release sessions after every operation, including failure and
  cancellation. No idle preload, retained sessions, polling or cross-activation
  result cache. Session retention remains a later product decision.
- Verify all 62 frozen CPU/DirectML annotated clicks, direct/selection context,
  bounds and negative origins; exercise cursor-specific activation, GPU recovery,
  cancellation, native activation/selection and no-runtime-load Settings smoke.
- Keep unrelated user UI edits intact. No provider/UI/settings changes. Build
  the dev/release bundles; do not install/update the daily app or merge main.

## Results

Implemented in `92818a8`. Production now uses the measured small DirectML
detector / tiny CPU recognizer split; full GPU remains an explicit diagnostic.
Batched compact outputs, delayed recognizer construction, conservative cursor
coverage, bounded same-frame recovery and detailed stage metrics are complete.

Paired fresh-process measurements: supplied Explorer p50 1724 → 1065 ms; ordinary
direct lookup with complete paragraph 1173 → 779 ms. Sessions are still disposed
after each operation. All 62 full-frame expectations pass on CPU/GPU/auto and both
forced GPU recovery paths; 63 cursor activations pass per route. Dev/release
builds, native lifecycle/Settings/selection, real resource release, isolated
deployment and release network-denied replay pass. Standards and behavior reviews
each report zero actionable findings. Unrelated user UI edits remain uncommitted.

[Evidence and reproduction](../../tests/ocr-corpus/latency/README.md). Game-load
performance remains unmeasured; the earlier overhaul's separate acceptance gaps
are not closed by these fixture results. No warm retention or background work
was added, and main/daily installation were not updated.
