# Final review paragraph regression

2026-10-15 final review: Standards 0 findings; Spec 1 P2 finding fixed. Three short wrapped prose columns were classified as independent table cells, truncating Context after every line.

`three-columns.png` is the unchanged 2560 × 1440 review reproduction: Segoe UI 28-pixel text at x=100/700/1300, with `Read this.` at y=100 and `Then leave.` at y=138. Its SHA-256 is `922E2150CDE1FEF1DBAF535F48EB29D94111B26016B71135D5CC2670A5E29D3C`. Independent annotations freeze three complete `Read this. Then leave.` paragraphs and six physical clicks/occurrence offsets. `three-columns-long.png` adds `Stay nearby.` at y=176 in each column; its independently transcribed annotations freeze three complete paragraphs and nine clicks. The generator records the literal source, but the frozen bitmaps are the test inputs. No screenshot was resized or changed during tuning.

Both annotations and images were frozen before the fix. `before/` records complete tiny CPU replay against unchanged grouping: six and nine single-line groups respectively, rejected by the paragraph checker. The same pixels in `cpu/` and `gpu/` now produce three complete paragraphs each, with all 15 direct/selection targets, contexts, exact offsets and separate column memberships correct on both routes. The checker also verifies group text multiplicity and a bijection between annotated paragraphs and actual selection containers; detector result indices need not match across engines.

The fix requires additional table evidence beyond three short horizontal peers: the nearest aligned row must have vertical separation beyond ordinary wrapping, measured against typical glyph height across both rows. Explorer's repeated 28-pixel rows have roughly 11–13-pixel date/type text, even when a name region is taller; these remain separate cells. The prose fixtures have 38-pixel line pitch over roughly 23–26-pixel text. Merely adding more wrapped prose lines does not make a table. Recognized words and punctuation are untouched.

All existing 47 CPU and actual small-detector DirectML expectations also pass: ordinary/reported folders, geometry/negative origin/tilt, and wrapped paragraphs/choices. Existing physical bounds and exact CPU textured alignment expectations remain intact; differently sized detectors are not required to produce identical numeric boxes. Reports are alongside the new cases in `cpu/` and `gpu/`.

Supported development build succeeded. `native/` retains 142 passing integrated assertions, including complete definition/translation payloads and Context rendering, and 14 passing OCR assertions. Initial native activation hit the historically intermittent inherited busy-cursor assertion; its report is retained as `activation-first.txt`. One isolated rerun passed all 35 assertions in `activation-rerun.txt`. No overlay code was changed. Final stable dev/release builds are coordinated by the root agent after integration. Game/load, full native offline startup and absent-English-pack-machine acceptance remain unavailable as recorded in ticket 07.

Reproduce sequentially after supported development build/registration:

```powershell
$exe = "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe"
foreach ($engine in @('cpu', 'gpu')) {
    & tests/ocr-corpus/check.ps1 -Executable $exe -ReportDirectory "$PWD/.artifacts/review-$engine" -Engine $engine -RequireReportedSuccess
    & tests/ocr-corpus/check.ps1 -Executable $exe -ReportDirectory "$PWD/.artifacts/review-$engine/geometry" -Engine $engine -Annotations "$PWD/tests/ocr-corpus/geometry-annotations.json"
    & tests/ocr-corpus/check-paragraphs.ps1 -Executable $exe -ReportDirectory "$PWD/.artifacts/review-$engine" -Engine $engine
    foreach ($name in @('three-columns', 'three-columns-long')) {
        & tests/ocr-corpus/check-paragraphs.ps1 -Executable $exe -ReportDirectory "$PWD/.artifacts/review-$engine" -Engine $engine -Annotations "$PWD/tests/ocr-corpus/$name.annotations.json"
    }
}
```
