param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('cpu','gpu','hybrid','auto')][string]$Engine = 'gpu',
    [ValidateRange(1,100)][int]$Runs = 10,
    [string]$Image = (Join-Path $PSScriptRoot 'reported-folders.png'), [string]$Cursor)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$samples = @()
for ($index=1; $index -le $Runs; $index++) {
    $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory "$Engine-$index.json"))
    $cursorArgs = if ($Cursor) { @('--cursor', $Cursor) } else { @() }
    $process = Start-Process -FilePath $Executable -ArgumentList (@('--ocr-image', ('"'+$Image+'"'), ('"'+$reportPath+'"'),
        '--engine', $Engine) + $cursorArgs) -WindowStyle Hidden -PassThru
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Replay failed: $reportPath" }
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    if (-not $report.stages -or ($Engine -in @('gpu','hybrid') -and $report.stages.executionPath -ne 'DirectML') -or
        ($Engine -eq 'cpu' -and $report.stages.executionPath -ne 'CPU')) { throw 'Unexpected execution path.' }
    $samples += [ordered]@{run=$index;totalMs=$report.totalMs;ocrMs=$report.ocrMs;stages=$report.stages}
}
$totals=@($samples.totalMs | Sort-Object)
$middle=[int][Math]::Floor($Runs/2)
$median=if($Runs % 2) {$totals[$middle]} else {($totals[$middle-1]+$totals[$middle])/2}
$summary=[ordered]@{engine=$Engine;imageSha256=(Get-FileHash -LiteralPath $Image -Algorithm SHA256).Hash;
    executableSha256=(Get-FileHash -LiteralPath $Executable -Algorithm SHA256).Hash;
    cursor=$Cursor;count=$Runs;p50Ms=$median;p95Ms=$totals[[Math]::Ceiling($Runs*.95)-1];
    method='Sequential fresh processes and fresh sessions; OS file caches not flushed; includes file decode and cleanup; excludes live capture and provider latency.';
    runs=$samples}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'summary.json') -Encoding UTF8
Write-Host "$Engine p50 $([Math]::Round($summary.p50Ms))ms / p95 $([Math]::Round($summary.p95Ms))ms"
