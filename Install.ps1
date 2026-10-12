param([switch]$NoBuild, [switch]$NoLaunch, [switch]$TrustCertificate)
$ErrorActionPreference = 'Stop'
if (-not $NoBuild -and -not $TrustCertificate) { & (Join-Path $PSScriptRoot 'Build.ps1') }
$bundleRoot = Join-Path $PSScriptRoot 'dist/Lexnip'
if ($TrustCertificate) { & (Join-Path $bundleRoot 'Launch.ps1') -TrustCertificate; return }
& (Join-Path $bundleRoot 'Install.ps1') -NoLaunch:$NoLaunch
