param([Parameter(Mandatory)][string]$BeforeExecutable,
    [Parameter(Mandatory)][string]$AfterExecutable,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateRange(3,100)][int]$Runs = 10,
    [switch]$Warm,
    [ValidateRange(0,100)][double]$MinimumImprovementPercent = 30)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$samples = @{ before = @(); after = @() }
# Equal warm-up runs populate OS/driver caches. Every measured activation still uses a new process and sessions.
for ($run = 0; $run -le $Runs; $run++) {
    $order = if ($run % 2) { @('before','after') } else { @('after','before') }
    foreach ($variant in $order) {
        $exe = if ($variant -eq 'before') { $BeforeExecutable } else { $AfterExecutable }
        $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory "$variant-$run.json"))
        $warmArgs = if ($Warm) { @('--warm') } else { @() }
        $process = Start-Process -FilePath $exe -ArgumentList (@('--activation-latency', ('"' + $reportPath + '"')) + $warmArgs) -WindowStyle Hidden -PassThru
        $null = $process.Handle
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Activation benchmark failed: $reportPath" }
        $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
        if ($report.error -or $report.activationMs -le 0) { throw "Invalid activation result: $reportPath" }
        if ($run -gt 0) { $samples[$variant] += $report.activationMs }
    }
}
function Summarize($values) {
    $sorted = @($values | Sort-Object)
    $middle = [int][Math]::Floor($sorted.Count / 2)
    $median = if ($sorted.Count % 2) { $sorted[$middle] } else { ($sorted[$middle-1] + $sorted[$middle]) / 2 }
    return [ordered]@{ p50Ms = $median; p95Ms = $sorted[[Math]::Ceiling($sorted.Count * .95)-1]; runs = $values }
}
$before = Summarize $samples.before
$after = Summarize $samples.after
$improvement = 100 * (1 - $after.p50Ms / $before.p50Ms)
$summary = [ordered]@{ before = $before; after = $after; improvementPercent = $improvement; warm = [bool]$Warm;
    beforeAssemblySha256 = (Get-FileHash ([IO.Path]::ChangeExtension($BeforeExecutable, '.dll'))).Hash;
    afterAssemblySha256 = (Get-FileHash ([IO.Path]::ChangeExtension($AfterExecutable, '.dll'))).Hash;
    method = 'Alternating paired fresh processes, one unmeasured warm-up per variant. Real native shortcut callback, desktop capture, OCR, layout, first popup paint and DwmFlush. Provider remains pending. OS/driver caches are not flushed.' }
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'summary.json') -Encoding UTF8
Write-Host "Activation p50 $([Math]::Round($before.p50Ms)) -> $([Math]::Round($after.p50Ms)) ms, $([Math]::Round($improvement,1))% faster."
if ($improvement -lt $MinimumImprovementPercent) { throw "Activation improvement is below $MinimumImprovementPercent%." }
