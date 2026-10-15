# OCR latency follow-up

Status: claimed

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

Pending implementation verification.
