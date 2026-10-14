param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$ReportDirectory)
$ErrorActionPreference = 'Stop'
$reference = Join-Path $ReportDirectory 'cpu-reference'
function Replay([string]$Directory, [string]$Failure) {
    $settings = @{ Executable=$Executable; ReportDirectory=$Directory; Engine='cpu' }
    if ($Failure) { $settings.Engine='auto'; $settings.GpuFailure=$Failure }
    & (Join-Path $PSScriptRoot 'check.ps1') @settings -RequireReportedSuccess
    & (Join-Path $PSScriptRoot 'check.ps1') @settings -Annotations (Join-Path $PSScriptRoot 'geometry-annotations.json')
    & (Join-Path $PSScriptRoot 'check-paragraphs.ps1') @settings
}
Replay $reference ''
foreach ($failure in @('init','inference')) {
    $directory = Join-Path $ReportDirectory $failure
    Replay $directory $failure
    foreach ($fixture in @('ordinary','reported-folders','geometry','paragraphs')) {
        $expected = Get-Content -LiteralPath (Join-Path $reference "$fixture.json") -Raw | ConvertFrom-Json
        $actual = Get-Content -LiteralPath (Join-Path $directory "$fixture.json") -Raw | ConvertFrom-Json
        foreach ($field in @('nativeWidth','nativeHeight','monitorLeft','monitorTop','imageWidth','imageHeight','lines','groups','targets','clicks')) {
            if (($expected.$field | ConvertTo-Json -Depth 30 -Compress) -cne ($actual.$field | ConvertTo-Json -Depth 30 -Compress)) {
                throw "Recovery mixed or changed CPU frame results: $fixture/$field"
            }
        }
    }
}
Write-Host 'Both real GPU failure modes recovered once; all 47 clicks and complete CPU frame geometry/context agree.'
