param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('windows','cpu','gpu','hybrid','auto')][string]$Engine = 'windows', [switch]$RequireReportedSuccess,
    [string]$Annotations = (Join-Path $PSScriptRoot 'annotations.json'),
    [ValidateSet('init','inference')][string]$GpuFailure)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$results = @()
foreach ($fixture in (Get-Content -LiteralPath $Annotations -Raw | ConvertFrom-Json)) {
    $image = Join-Path $PSScriptRoot $fixture.image
    $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory ($fixture.id + '.json')))
    $originX = if ($fixture.origin) { $fixture.origin.x } else { 0 }
    $originY = if ($fixture.origin) { $fixture.origin.y } else { 0 }
    $points = @($fixture.clicks | ForEach-Object { "$($_.x + $originX),$($_.y + $originY)" })
    $originArgs = if ($fixture.origin) { @('--origin', "$originX,$originY") } else { @() }
    $failureArgs = if ($GpuFailure) { @('--gpu-failure', $GpuFailure) } else { @() }
    $process = Start-Process -FilePath $Executable -ArgumentList (@('--ocr-image', ('"' + $image + '"'), ('"' + $reportPath + '"'), '--engine', $Engine) + $failureArgs + $originArgs + $points) -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Replay failed: $reportPath" }
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    if ($Engine -eq 'cpu' -and $report.stages.executionPath -ne 'CPU') { throw 'CPU replay did not use the requested execution path.' }
    if ($Engine -in @('gpu','hybrid') -and ($report.stages.executionPath -ne 'DirectML' -or $report.stages.detector -ne 'small')) { throw 'GPU replay did not use small detection through DirectML.' }
    if ($Engine -eq 'hybrid' -and $report.stages.recognitionExecutionPath -ne 'CPU') { throw 'Hybrid recognition did not use CPU.' }
    if ($GpuFailure) {
        $expectedStage = if ($GpuFailure -eq 'init') { 'model-load' } else { 'detection' }
        if ($report.stages.executionPath -ne 'CPU' -or $report.stages.detector -ne 'tiny' -or
            $report.stages.fallbackCount -ne 1 -or $report.stages.failureStage -ne $expectedStage -or
            $report.stages.failedAttemptMs -le 0 -or $report.ocrMs -lt $report.stages.failedAttemptMs) { throw 'GPU failure did not recover once through a complete CPU operation.' }
    }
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
            $geometryFailure = $b.left -lt $originX -or $b.top -lt $originY -or $b.right -gt ($fixture.width + $originX) -or $b.bottom -gt ($fixture.height + $originY) -or $b.right -le $b.left -or $b.bottom -le $b.top
            if ($expected.expectedBounds) {
                $e = $expected.expectedBounds
                $geometryFailure = $geometryFailure -or $b.left -lt ($e.left + $originX) -or $b.right -gt ($e.right + $originX) -or $b.top -lt ($e.top + $originY) -or $b.bottom -gt ($e.bottom + $originY)
            }
            # The numeric baseline is from the tiny CPU detector; common physical
            # bounds above remain frozen for both differently sized detectors.
            if ($expected.alignmentBaselineBounds -and $report.stages.executionPath -eq 'CPU') {
                $e = $expected.alignmentBaselineBounds
                $geometryFailure = $geometryFailure -or $b.left -ne ($e.left + $originX) -or $b.right -ne ($e.right + $originX) -or $b.top -ne ($e.top + $originY) -or $b.bottom -ne ($e.bottom + $originY)
            }
            $context = $actual.target.context
            if ($context.targetStart -lt 0 -or $context.targetStart + $actual.target.text.Length -gt $context.text.Length -or
                $context.text.Substring($context.targetStart, $actual.target.text.Length) -cne $actual.target.text) { throw 'Selected occurrence does not identify its exact source text.' }
        }
        $wrongDirect = $report.PSObject.Properties.Name -contains 'monitorLeft' -and $actual.directTarget.text -cne $expected.target
        $results += [ordered]@{ fixture=$fixture.id; target=$expected.target; x=$expected.x; y=$expected.y; missedWord=$missed; wrongWord=$wrongWord; wrongSelection=$wrongSelection; wrongDirect=$wrongDirect; wrongContext=$wrongContext; wrongOccurrence=$wrongOccurrence; geometryFailure=$geometryFailure }
    }
}
$results | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'results.json') -Encoding UTF8
if (@($results | Where-Object { ($_.fixture -ne 'reported-folders' -or $RequireReportedSuccess) -and ($_.missedWord -or $_.wrongWord -or $_.wrongSelection -or $_.wrongDirect -or $_.wrongContext -or $_.wrongOccurrence -or $_.geometryFailure) }).Count) { throw 'Screenshot-to-snapshot expectations failed.' }
Write-Host 'Screenshot-to-snapshot checks passed.'
