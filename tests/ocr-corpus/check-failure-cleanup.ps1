param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$fixture = Join-Path $PSScriptRoot 'ordinary.png'
# Native-stage cancellation uses the measured timing in --ocr-lifetime-checks.
foreach ($delay in @(0,50)) {
    $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory "canceled-$delay.json"))
    $process = Start-Process -FilePath $Executable -ArgumentList @('--ocr-image', ('"' + $fixture + '"'), ('"' + $reportPath + '"'), '--engine', 'auto', '--gpu-failure', 'inference', '--cancel-after', $delay) -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    if ($process.ExitCode -ne 0 -or -not $report.canceled -or $report.stages -or $report.targets) { throw 'Canceled GPU work published a result.' }
}
# Damage only this explicit diagnostic build's CPU model, restoring it even on
# assertion failure. No source asset or installed daily-use bundle is changed.
$appRoot = [IO.Path]::GetFullPath((Split-Path $Executable -Parent))
$assetPath = [IO.Path]::GetFullPath((Join-Path $appRoot 'Assets/Ocr/tiny-det.onnx'))
if (-not $assetPath.StartsWith($appRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Diagnostic asset escaped app directory.' }
if (@(Get-Process -Name Lexnip.Dev,Lexnip -ErrorAction SilentlyContinue | Where-Object Path -eq $Executable).Count) { throw 'Quit the app before the deliberate asset failure diagnostic.' }
$original = [IO.File]::ReadAllBytes($assetPath)
try {
    [IO.File]::WriteAllBytes($assetPath, [byte[]]@(0))
    $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory 'cpu-failure.json'))
    $process = Start-Process -FilePath $Executable -ArgumentList @('--ocr-image', ('"' + $fixture + '"'), ('"' + $reportPath + '"'), '--engine', 'auto', '--gpu-failure', 'init') -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    if ($process.ExitCode -ne 1 -or $report.failure -notlike '*integrity*tiny-det.onnx*' -or $report.targets) { throw 'Failed CPU recovery did not surface the existing OCR failure.' }
} finally { [IO.File]::WriteAllBytes($assetPath, $original) }
Write-Host 'Canceled GPU operations published no snapshot; failed CPU recovery surfaced an OCR error and its asset was restored.'
