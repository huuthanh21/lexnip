param([switch]$AgentChecks)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name OverlayPrototype -ErrorAction SilentlyContinue) { throw 'Quit Lexnip through the tray before rebuilding.' }
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '.artifacts'))
New-Item -ItemType Directory -Force -Path $artifactRoot | Out-Null
$bundleRoot = Join-Path $artifactRoot 'Lexnip'
$previousRoot = Join-Path $artifactRoot 'Lexnip.previous'
$stagingRoot = Join-Path $artifactRoot ('Lexnip.staging-' + [Guid]::NewGuid().ToString('N'))

function Remove-BuildDirectory([string]$Path) {
    $absolutePath = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($absolutePath) -ne $artifactRoot -or [IO.Path]::GetFileName($absolutePath) -notlike 'Lexnip.*') {
        throw 'Build cleanup target escaped the intended artifact directory.'
    }
    if (Test-Path -LiteralPath $absolutePath) { Remove-Item -LiteralPath $absolutePath -Recurse -Force }
}

try {
    # Publish completely before replacing the runnable build. Keep one rollback.
    & (Join-Path $PSScriptRoot 'scripts/package.ps1') -OutputDirectory $stagingRoot
    if ($AgentChecks) { & (Join-Path $stagingRoot 'Launch.ps1') -AgentChecks }
    Remove-BuildDirectory $previousRoot
    if (Test-Path -LiteralPath $bundleRoot) { Move-Item -LiteralPath $bundleRoot -Destination $previousRoot }
    try { Move-Item -LiteralPath $stagingRoot -Destination $bundleRoot }
    catch {
        if (Test-Path -LiteralPath $previousRoot) { Move-Item -LiteralPath $previousRoot -Destination $bundleRoot }
        throw
    }
    Write-Host 'Build ready. Double-click Run.cmd or run .\Run.ps1.'
} finally { Remove-BuildDirectory $stagingRoot }
