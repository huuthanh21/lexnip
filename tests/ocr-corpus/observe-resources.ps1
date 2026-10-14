param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('cpu','gpu','auto')][string]$Engine = 'gpu', [ValidateSet('init','inference')][string]$GpuFailure)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$name = if ($GpuFailure) { "$Engine-$GpuFailure" } else { $Engine }
$reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory "lifetime-$name.json"))
$fixture = Join-Path $PSScriptRoot 'ordinary.png'
$arguments = @('--ocr-lifetime-checks', ('"' + $fixture + '"'), ('"' + $reportPath + '"'), '--engine', $Engine)
if ($GpuFailure) { $arguments += @('--gpu-failure', $GpuFailure) }
$process = Start-Process -FilePath $Executable -ArgumentList $arguments -PassThru -WindowStyle Hidden
$null = $process.Handle
$observations = @()
while (-not $process.HasExited) {
    $sample = Get-Counter -Counter '\GPU Process Memory(*)\Dedicated Usage','\GPU Process Memory(*)\Shared Usage','\GPU Engine(*)\Utilization Percentage' -ErrorAction SilentlyContinue
    $matches = @($sample.CounterSamples | Where-Object InstanceName -like "pid_$($process.Id)_*")
    $observations += [ordered]@{ utc=[DateTime]::UtcNow; dedicatedBytes=($matches | Where-Object Path -like '*\dedicated usage' | Measure-Object CookedValue -Sum).Sum;
        sharedBytes=($matches | Where-Object Path -like '*\shared usage' | Measure-Object CookedValue -Sum).Sum;
        engines=@($matches | Where-Object Path -like '*\utilization percentage' | Select-Object InstanceName,CookedValue) }
}
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Lifetime operation failed: $reportPath" }
$observations | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $ReportDirectory "gpu-counters-$name.json") -Encoding UTF8
Write-Host "Lifetime checks and per-process GPU observations saved for $Engine."
