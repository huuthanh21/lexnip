# Offline bundle checks

The checker copies each bundle to a temporary directory and runs CPU and production auto replay in a zero-capability AppContainer. It verifies outbound networking is denied and missing/corrupt weights fail without a snapshot. It removes the temporary profile and files afterwards.

Recorded fixture checks passed on both bundles. Windows selected five of eight supplied folder labels with four exact contexts; the replacement selected all eight with exact contexts. These checks do not establish physical game performance, full tray startup offline or operation on a machine without the Windows English OCR pack. Those acceptance items remain open in [ticket 07](../../../.scratch/ocr-engine-overhaul-v1/issues/07-offline-release-and-game-acceptance.md).

Write generated reports under ignored `.artifacts/`. Historical reports remain in Git history. See the [final benchmark summary](../latency/README.md) for later latency measurements.

Run sequentially after building both bundles:

```powershell
& tests/ocr-corpus/check-offline.ps1 -Bundle "$PWD/dist/Lexnip.Dev" -Fixture "$PWD/tests/ocr-corpus/reported-folders.png" -ReportDirectory "$PWD/.artifacts/offline-dev"
& tests/ocr-corpus/check-offline.ps1 -Bundle "$PWD/dist/Lexnip" -Fixture "$PWD/tests/ocr-corpus/reported-folders.png" -ReportDirectory "$PWD/.artifacts/offline-release"
& tests/ocr-corpus/observe-resources.ps1 -Executable "$PWD/dist/Lexnip.Dev/app/Lexnip.Dev.exe" -ReportDirectory "$PWD/.artifacts/explorer-resources" -Engine gpu -Fixture "$PWD/tests/ocr-corpus/reported-folders.png"
```
