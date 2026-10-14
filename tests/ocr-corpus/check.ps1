param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('windows','cpu')][string]$Engine = 'windows', [switch]$RequireReportedSuccess)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$results = @()
foreach ($fixture in (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'annotations.json') -Raw | ConvertFrom-Json)) {
    $image = Join-Path $PSScriptRoot $fixture.image
    $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory ($fixture.id + '.json')))
    $points = @($fixture.clicks | ForEach-Object { "$($_.x),$($_.y)" })
    $process = Start-Process -FilePath $Executable -ArgumentList (@('--ocr-image', ('"' + $image + '"'), ('"' + $reportPath + '"'), '--engine', $Engine) + $points) -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Replay failed: $reportPath" }
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    if ($Engine -eq 'cpu' -and $report.stages.executionPath -ne 'CPU') { throw 'CPU replay did not use the requested execution path.' }
    if ($report.nativeWidth -ne $fixture.width -or $report.nativeHeight -ne $fixture.height) { throw 'Native image dimensions changed.' }
    for ($i = 0; $i -lt $fixture.clicks.Count; $i++) {
        $expected = $fixture.clicks[$i]; $actual = $report.clicks[$i]
        $missed = $null -ne $expected.target -and -not @($report.targets | Where-Object text -eq $expected.target).Count
        $wrongWord = $null -ne $actual.target -and $actual.target.text -cne $expected.target
        $wrongSelection = $actual.target.text -cne $expected.target
        $wrongContext = $null -ne $expected.context -and $actual.target.context.text -cne $expected.context
        $wrongOccurrence = $null -ne $expected.targetStart -and $actual.target.context.targetStart -ne $expected.targetStart
        $geometryFailure = $false
        if ($null -ne $actual.target) {
            $b = $actual.target.bounds
            $geometryFailure = $b.left -lt 0 -or $b.top -lt 0 -or $b.right -gt $fixture.width -or $b.bottom -gt $fixture.height -or $b.right -le $b.left -or $b.bottom -le $b.top
            if ($expected.expectedBounds) {
                $e = $expected.expectedBounds
                $geometryFailure = $geometryFailure -or $b.left -lt $e.left -or $b.right -gt $e.right -or $b.top -lt $e.top -or $b.bottom -gt $e.bottom
            }
            $context = $actual.target.context
            if ($context.targetStart -lt 0 -or $context.targetStart + $actual.target.text.Length -gt $context.text.Length -or
                $context.text.Substring($context.targetStart, $actual.target.text.Length) -cne $actual.target.text) { throw 'Selected occurrence does not identify its exact source text.' }
        }
        $results += [ordered]@{ fixture=$fixture.id; target=$expected.target; x=$expected.x; y=$expected.y; missedWord=$missed; wrongWord=$wrongWord; wrongSelection=$wrongSelection; wrongContext=$wrongContext; wrongOccurrence=$wrongOccurrence; geometryFailure=$geometryFailure }
    }
}
$results | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'results.json') -Encoding UTF8
if (@($results | Where-Object { ($_.fixture -eq 'ordinary' -or $RequireReportedSuccess) -and ($_.missedWord -or $_.wrongWord -or $_.wrongSelection -or $_.wrongContext -or $_.wrongOccurrence -or $_.geometryFailure) }).Count) { throw 'Screenshot-to-snapshot expectations failed.' }
Write-Host 'Ordinary screenshot-to-snapshot checks passed. Reported failures recorded separately.'
