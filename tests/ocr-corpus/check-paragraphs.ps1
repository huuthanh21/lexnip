param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('windows','cpu','gpu','auto')][string]$Engine = 'cpu',
    [ValidateSet('init','inference')][string]$GpuFailure)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$fixture = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'paragraphs.annotations.json') -Raw | ConvertFrom-Json
$image = Join-Path $PSScriptRoot $fixture.image
$reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory 'paragraphs.json'))
$points = @($fixture.clicks | ForEach-Object { "$($_.x),$($_.y)" })
$failureArgs = if ($GpuFailure) { @('--gpu-failure', $GpuFailure) } else { @() }
$process = Start-Process -FilePath $Executable -ArgumentList (@('--ocr-image', ('"' + $image + '"'), ('"' + $reportPath + '"'), '--engine', $Engine) + $failureArgs + $points) -PassThru -WindowStyle Hidden
$null = $process.Handle
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Replay failed: $reportPath" }
$report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
if ($Engine -eq 'gpu' -and ($report.stages.executionPath -ne 'DirectML' -or $report.stages.detector -ne 'small')) { throw 'GPU replay did not use small detection through DirectML.' }
if ($GpuFailure -and ($report.stages.executionPath -ne 'CPU' -or $report.stages.detector -ne 'tiny' -or $report.stages.fallbackCount -ne 1)) { throw 'GPU failure did not recover once on CPU.' }
if ($report.nativeWidth -ne $fixture.width -or $report.nativeHeight -ne $fixture.height) { throw 'Native image dimensions changed.' }
foreach ($group in $fixture.groups) {
    if (@($report.groups | Where-Object text -CEQ $group).Count -ne 1) { throw "Complete paragraph missing: $group" }
}
for ($i = 0; $i -lt $fixture.clicks.Count; $i++) {
    $expected = $fixture.clicks[$i]; $actual = $report.clicks[$i].target
    $text = $fixture.groups[$expected.group]
    if ($actual.text -cne $expected.target -or $actual.context.text -cne $text -or $actual.context.targetStart -ne $expected.targetStart) {
        throw "Wrong selected occurrence/context at $($expected.x),$($expected.y)"
    }
    if ($report.groups[$actual.group].text -cne $text -or $text.Substring($actual.context.targetStart, $actual.text.Length) -cne $actual.text) {
        throw 'Selection container and exact source occurrence disagree.'
    }
}
Write-Host 'Complete spatial paragraphs, column/choice boundaries, reading order and selected occurrences passed.'
