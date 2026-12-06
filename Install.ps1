param([switch]$NoBuild, [switch]$NoLaunch, [switch]$TrustCertificate)
$ErrorActionPreference = 'Stop'
if (-not $TrustCertificate -and (Test-Path 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Uninstall/huuthanh21.Lexnip_is1')) {
    throw 'Uninstall the Setup.exe copy of Lexnip in Windows Settings before installing a local build. Your settings and sign-ins will be kept.'
}
if (-not $NoBuild -and -not $TrustCertificate) { & (Join-Path $PSScriptRoot 'Build.ps1') }
$bundleRoot = Join-Path $PSScriptRoot 'dist/Lexnip'
if ($TrustCertificate) { & (Join-Path $bundleRoot 'Launch.ps1') -TrustCertificate; return }
& (Join-Path $bundleRoot 'Install.ps1') -NoLaunch:$NoLaunch
