param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('cpu','gpu','hybrid','auto')][string]$Engine = 'cpu')
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
$results = @()
$annotations = @('annotations.json','geometry-annotations.json','paragraphs.annotations.json','three-columns.annotations.json','three-columns-long.annotations.json','cursor.annotations.json')
foreach ($annotation in $annotations) {
    foreach ($fixture in @(Get-Content -LiteralPath (Join-Path $PSScriptRoot $annotation) -Raw | ConvertFrom-Json)) {
        $originX = if ($fixture.origin) { $fixture.origin.x } else { 0 }
        $originY = if ($fixture.origin) { $fixture.origin.y } else { 0 }
        for ($index = 0; $index -lt $fixture.clicks.Count; $index++) {
            $expected = $fixture.clicks[$index]
            $point = "$($expected.x + $originX),$($expected.y + $originY)"
            $image = Join-Path $PSScriptRoot $fixture.image
            $reportPath = [IO.Path]::GetFullPath((Join-Path $ReportDirectory "$($fixture.id)-$index.json"))
            $process = Start-Process -FilePath $Executable -ArgumentList @('--ocr-image', ('"'+$image+'"'), ('"'+$reportPath+'"'),
                '--engine', $Engine, '--origin', "$originX,$originY", '--cursor', $point, $point) -WindowStyle Hidden -PassThru
            $null = $process.Handle
            $process.WaitForExit()
            if ($process.ExitCode -ne 0) { throw "Cursor replay failed: $reportPath" }
            $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
            $actual = $report.clicks[0].directTarget
            $context = if ($fixture.groups -and $null -ne $expected.target) { $fixture.groups[$expected.group] } else { $expected.context }
            if ($actual.text -cne $expected.target -or ($null -ne $context -and $actual.context.text -cne $context) -or
                ($null -ne $expected.targetStart -and $actual.context.targetStart -ne $expected.targetStart)) {
                throw "Cursor target/context/occurrence changed: $reportPath"
            }
            if ($null -eq $expected.target -and $report.stages.cursorFiltered -and -not $report.stages.cursorFallback) {
                throw 'Off-text activation did not return full selection coverage.'
            }
            if ($expected.requireFallback -and (-not $report.stages.cursorFiltered -or -not $report.stages.cursorFallback -or
                $report.lines.Count -ne $expected.fullLineCount)) { throw 'Detector hit in a word gap did not recover the full selection snapshot.' }
            if ($actual -and $expected.expectedBounds) {
                $a=$actual.bounds; $e=$expected.expectedBounds
                if ($a.left -lt ($e.left+$originX) -or $a.top -lt ($e.top+$originY) -or
                    $a.right -gt ($e.right+$originX) -or $a.bottom -gt ($e.bottom+$originY)) { throw "Cursor bounds changed: $reportPath" }
            }
            $results += [ordered]@{fixture=$fixture.id; click=$index; target=$expected.target; passed=$true;
                filtered=$report.stages.cursorFiltered; fallback=$report.stages.cursorFallback;
                detected=$report.stages.detectedRegions; processed=$report.stages.recognitionRegions; totalMs=$report.totalMs}
        }
    }
}
$results | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'results.json') -Encoding UTF8
Write-Host "All $($results.Count) cursor activations retain exact targets, paragraph context, occurrence and full off-text selection."
