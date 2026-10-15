param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('windows','cpu','gpu','hybrid','auto')][string]$Engine = 'cpu',
    [ValidateSet('init','inference')][string]$GpuFailure,
    [string]$Annotations = (Join-Path $PSScriptRoot 'paragraphs.annotations.json'))
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$fixture = Get-Content -LiteralPath $Annotations -Raw | ConvertFrom-Json
$image = Join-Path $PSScriptRoot $fixture.image
$reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory ($fixture.id + '.json')))
$points = @($fixture.clicks | ForEach-Object { "$($_.x),$($_.y)" })
$failureArgs = if ($GpuFailure) { @('--gpu-failure', $GpuFailure) } else { @() }
$process = Start-Process -FilePath $Executable -ArgumentList (@('--ocr-image', ('"' + $image + '"'), ('"' + $reportPath + '"'), '--engine', $Engine) + $failureArgs + $points) -PassThru -WindowStyle Hidden
$null = $process.Handle
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Replay failed: $reportPath" }
$report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
if ($Engine -in @('gpu','hybrid') -and ($report.stages.executionPath -ne 'DirectML' -or $report.stages.detector -ne 'small')) { throw 'GPU replay did not use small detection through DirectML.' }
if ($Engine -eq 'hybrid' -and $report.stages.recognitionExecutionPath -ne 'CPU') { throw 'Hybrid recognition did not use CPU.' }
if ($GpuFailure -and ($report.stages.executionPath -ne 'CPU' -or $report.stages.detector -ne 'tiny' -or $report.stages.fallbackCount -ne 1)) { throw 'GPU failure did not recover once on CPU.' }
if ($report.nativeWidth -ne $fixture.width -or $report.nativeHeight -ne $fixture.height) { throw 'Native image dimensions changed.' }
if ($report.groups.Count -ne $fixture.groups.Count) { throw 'Unexpected paragraph count.' }
foreach ($group in ($fixture.groups | Select-Object -Unique)) {
    $expectedCount = @($fixture.groups | Where-Object { $_ -ceq $group }).Count
    if (@($report.groups | Where-Object text -CEQ $group).Count -ne $expectedCount) { throw "Complete paragraph missing: $group" }
}
$memberships = @{}
for ($i = 0; $i -lt $fixture.clicks.Count; $i++) {
    $expected = $fixture.clicks[$i]; $actual = $report.clicks[$i].target
    $text = $fixture.groups[$expected.group]
    if ($actual.text -cne $expected.target -or $actual.context.text -cne $text -or $actual.context.targetStart -ne $expected.targetStart) {
        throw "Wrong selected occurrence/context at $($expected.x),$($expected.y)"
    }
    if ($report.groups[$actual.group].text -cne $text -or $text.Substring($actual.context.targetStart, $actual.text.Length) -cne $actual.text) {
        throw 'Selection container and exact source occurrence disagree.'
    }
    $direct = $report.clicks[$i].directTarget
    if ($memberships.ContainsKey($expected.group)) {
        if ($memberships[$expected.group] -ne $actual.group) { throw 'Wrapped paragraph was split.' }
    } else {
        if ($memberships.ContainsValue($actual.group)) { throw 'Separate paragraphs were merged.' }
        $memberships[$expected.group] = $actual.group
    }
    if ($direct.text -cne $expected.target -or $direct.group -ne $actual.group -or $direct.context.text -cne $text -or
        $direct.context.targetStart -ne $expected.targetStart) { throw 'Direct lookup and selection paragraph/occurrence disagree.' }
}
Write-Host 'Complete spatial paragraphs, column/choice boundaries, reading order and selected occurrences passed.'
