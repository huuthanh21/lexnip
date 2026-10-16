# GPU recovery and resource checks

Fallback checks generate a fresh CPU reference and compare forced GPU initialization and inference recovery against it. Cleanup checks exercise cancellation and CPU asset failure. Resource checks sample process/GPU use around operation-scoped sessions. Sampling can miss short peaks, and process caches can remain after disposal.

Run sequentially after a development build and normal package registration. Write reports under ignored `.artifacts/`. Historical reports remain in Git history.

```powershell
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/gpu" -Engine gpu -RequireReportedSuccess
& tests/ocr-corpus/check.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/gpu" -Engine gpu -Annotations "$PWD/tests/ocr-corpus/geometry-annotations.json"
& tests/ocr-corpus/check-paragraphs.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/gpu" -Engine gpu
& tests/ocr-corpus/check-fallback.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/fallback"
& tests/ocr-corpus/check-failure-cleanup.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/failure-cleanup"
& tests/ocr-corpus/observe-resources.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/resources" -Engine gpu
& tests/ocr-corpus/observe-resources.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/resources" -Engine auto -GpuFailure inference
```
