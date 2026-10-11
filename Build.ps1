param([switch]$AgentChecks)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name Lexnip,OverlayPrototype -ErrorAction SilentlyContinue) { throw 'Quit Lexnip through the tray before rebuilding.' }
$distributionRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'dist'))
New-Item -ItemType Directory -Force -Path $distributionRoot | Out-Null
$bundleRoot = Join-Path $distributionRoot 'Lexnip'
$previousRoot = Join-Path $distributionRoot 'Lexnip.previous'
$stagingRoot = Join-Path $distributionRoot ('Lexnip.staging-' + [Guid]::NewGuid().ToString('N'))

function Remove-BuildDirectory([string]$Path) {
    $absolutePath = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($absolutePath) -ne $distributionRoot -or [IO.Path]::GetFileName($absolutePath) -notlike 'Lexnip.*') {
        throw 'Build cleanup target escaped the intended distribution directory.'
    }
    if (Test-Path -LiteralPath $absolutePath) { Remove-Item -LiteralPath $absolutePath -Recurse -Force }
}

try {
    # Publish completely before replacing the runnable build; restore on failure.
    & (Join-Path $PSScriptRoot 'scripts/package.ps1') -OutputDirectory $stagingRoot
    if ($AgentChecks) { & (Join-Path $stagingRoot 'Launch.ps1') -AgentChecks }
    Remove-BuildDirectory $previousRoot
    if (Test-Path -LiteralPath $bundleRoot) { Move-Item -LiteralPath $bundleRoot -Destination $previousRoot }
    try { Move-Item -LiteralPath $stagingRoot -Destination $bundleRoot }
    catch {
        if (Test-Path -LiteralPath $previousRoot) { Move-Item -LiteralPath $previousRoot -Destination $bundleRoot }
        throw
    }
    Remove-BuildDirectory $previousRoot
    Write-Host 'Build ready. Double-click Run.cmd or run .\Run.ps1.'
} finally { Remove-BuildDirectory $stagingRoot }
