# On-demand OCR latency follow-up

Verified 2026-10-16, implementation `92818a8`, Intel i5-14400F / Radeon RX 9060 XT,
ONNX Runtime 1.24.4. Exact OS/driver details are in `hardware.json`.

| Fresh-session file operation | Before p50 / p95 | After p50 / p95 |
| --- | ---: | ---: |
| Supplied 2560 × 1440 Explorer screenshot, full recognition | 1724 / 2769 ms | 1065 / 1075 ms |
| Ordinary fixture, direct lookup of detective with complete paragraph | 1173 / 1223 ms | 779 / 827 ms |

Ten paired trials per case alternate before/after order. Every trial uses a new
process and new sessions; OS/file caches are not flushed. Times include image
decode, preparation, model integrity/loading, inference, grouping, geometry,
lookup targets and disposal. They exclude live desktop capture and provider
latency. Before uses the dev assembly preserved before edits and the original
pinned recognizer, with matching unchanged runtime dependencies. After uses the
production `auto` route; direct lookup also supplies cursor `250,115` on the
ordinary fixture. Both routes return the exact annotated paragraph and occurrence.
These are fixture measurements, not game-load or first-definition acceptance.
`paired-summary.json` retains all 40 individual stage records and nearest-rank
p95 (the maximum of ten); `verification.json` records assembly/model hashes.

Full Explorer recognition is about 38% faster at the median. Its 116 recognized
line strings are identical before/after, including all eight folder labels.
Direct lookup is about 34% faster on the ordinary fixture. Different screenshots,
hardware and game contention may produce different results.

The production route keeps the existing small DirectML detector at 2560 / 0.45
and uses tiny CPU recognition. Complete-operation experiments favored that split
over full GPU recognition; explicit `gpu` remains available for diagnostics.
Recognition groups equal padded widths into batches, preserving the previous
native crop resize, BGR order, neutral padding, 320 minimum width and CTC geometry.
CPU batches target at most one million input floats; full GPU diagnostic batches
target 250,000, admitting one wide crop when necessary. Larger GPU batches reduced
inference time but increased cleanup. The cheaper BASIC graph-optimization trial
did not improve the result and was discarded.

The recognizer appends ArgMax/ReduceMax to the original Softmax and returns
winning class/probability per timestep. All original graph nodes and weights are
unchanged; the dictionary and confidence rule remain unchanged. The derivation
script and both hashes are recorded with the packaged models. Initialization is
now split into integrity, dictionary metadata, runtime/provider setup, detector
creation and recognizer creation. The recognizer is created after detection,
avoiding CPU recognizer workers during detection/preparation. Integrity checks
remain enabled on every operation.

Cursor recognition includes the connected set of potentially wrapped detector
regions, then applies normal paragraph grouping. Possible three-region rows keep
full recognition so table evidence is preserved. A detected region without an
actual selectable word at the cursor retries full recognition once using the
same frame, detections and sessions. Off-text activation retains full selection.
No inference sessions, results for future activations, preload or polling were
introduced; active lookup snapshots retain their existing lifetime.

Verification:

- All 62 original full-frame annotated clicks pass on CPU, full GPU and production
  auto, including punctuation, exact contexts/occurrences, physical bounds and
  negative origins. Both forced GPU initialization/inference recovery paths pass
  the same 62 checks. Release auto passes all 62 too.
- All 63 cursor activations pass on each of those three paths (189 operations).
  Each has 34 successful filtered activations and one explicit word-gap fallback
  to complete selection. CPU textured alignment bounds remain exact.
- Integrated/native activation checks, Settings startup with no native OCR runtime
  loaded, and live selection/refresh/cancellation/replacement/Quit pass. Reports
  are in `native/`; 14 isolated deployment assertions pass.
- Real operation/cancellation/fresh-session/blank-image lifetime checks pass for
  CPU, GPU, auto and forced recovery. Final sampled dedicated/shared GPU memory
  is zero on GPU-backed runs. Sampling can miss peaks; CLR/native caches and the
  diagnostic fixture can remain in process memory after session disposal.
- The release bundle completes CPU and production auto replay in a zero-capability
  AppContainer whose outbound TCP probe is denied with WSAEACCES/10013. Missing or
  corrupt weights fail locally without snapshots. This does not claim full tray
  startup offline or verification on a machine without the English OCR pack.
- Standards and behavior source reviews each found zero actionable issues.

Reproduce after building the development bundle:

```powershell
$exe = "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe"
& tests/ocr-corpus/check-cursor.ps1 -Executable $exe -Engine auto -ReportDirectory "$PWD/.artifacts/cursor-auto"
& tests/ocr-corpus/measure-latency.ps1 -Executable $exe -Engine auto -Runs 10 -ReportDirectory "$PWD/.artifacts/latency-auto"
& tests/ocr-corpus/measure-latency.ps1 -Executable $exe -Engine auto -Runs 10 -Image "$PWD/tests/ocr-corpus/ordinary.png" -Cursor '250,115' -ReportDirectory "$PWD/.artifacts/latency-direct"
```

Raw opt-in replay, paired comparison, forced recovery, lifetime and offline reports
remain under `.artifacts/ocr-latency/`. Daily installation was not updated.
