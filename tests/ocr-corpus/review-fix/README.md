# Short-column paragraph regression

Three short wrapped prose columns previously became separate table cells, truncating Context after every line. The frozen `three-columns.png` and `three-columns-long.png` fixtures require three complete paragraphs each. Their independent annotations cover 15 direct/selection clicks with exact context and occurrence offsets.

CPU and DirectML passed these cases and the original 47 annotated clicks in the recorded verification. Raw before/after reports and native check logs remain in Git history. Write new reports under ignored `.artifacts/`.

Run sequentially after a development build and normal package registration:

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
