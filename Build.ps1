param([switch]$AgentChecks, [switch]$Development)
$ErrorActionPreference = 'Stop'
$distributionRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'dist'))
New-Item -ItemType Directory -Force -Path $distributionRoot | Out-Null
$bundleName = if ($Development) { 'Lexnip.Dev' } else { 'Lexnip' }
$bundleRoot = Join-Path $distributionRoot $bundleName
if (Get-Process -Name Lexnip,Lexnip.Dev,OverlayPrototype -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($bundleRoot + '\', [StringComparison]::OrdinalIgnoreCase) }) {
    throw "Quit the running $bundleName build before rebuilding it. The installed copy can keep running."
}
$previousRoot = Join-Path $distributionRoot ($bundleName + '.previous')
$stagingRoot = Join-Path $distributionRoot ($bundleName + '.staging-' + [Guid]::NewGuid().ToString('N'))

function Remove-BuildDirectory([string]$Path) {
    $absolutePath = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($absolutePath) -ne $distributionRoot -or [IO.Path]::GetFileName($absolutePath) -notlike 'Lexnip.*') {
        throw 'Build cleanup target escaped the intended distribution directory.'
    }
    if (Test-Path -LiteralPath $absolutePath) { Remove-Item -LiteralPath $absolutePath -Recurse -Force }
}

try {
    # Publish completely before replacing the runnable build; restore on failure.
    & (Join-Path $PSScriptRoot 'scripts/package.ps1') -OutputDirectory $stagingRoot -Development:$Development
    if ($AgentChecks) {
        try { & (Join-Path $stagingRoot 'Launch.ps1') -AgentChecks }
        catch {
            $reports = Join-Path $PSScriptRoot ('.artifacts/checks/' + $bundleName)
            New-Item -ItemType Directory -Force -Path $reports | Out-Null
            foreach ($name in @('agent-checks.txt', 'activation-checks.txt')) {
                $report = Join-Path $stagingRoot ('app/' + $name)
                if (Test-Path -LiteralPath $report) { Copy-Item -LiteralPath $report -Destination $reports -Force }
            }
            throw
        }
    }
    Remove-BuildDirectory $previousRoot
    if (Test-Path -LiteralPath $bundleRoot) { Move-Item -LiteralPath $bundleRoot -Destination $previousRoot }
    try { Move-Item -LiteralPath $stagingRoot -Destination $bundleRoot }
    catch {
        if (Test-Path -LiteralPath $previousRoot) { Move-Item -LiteralPath $previousRoot -Destination $bundleRoot }
        throw
    }
    Remove-BuildDirectory $previousRoot
    Write-Host $(if ($Development) { 'Development build ready. Run Run.cmd.' } else { 'Release build ready. Run Install.cmd to install or update daily use.' })
} finally { Remove-BuildDirectory $stagingRoot }
