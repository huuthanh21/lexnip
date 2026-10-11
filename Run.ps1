param([switch]$Build, [switch]$AgentChecks, [switch]$SettingsSmoke, [switch]$TrustCertificate)
$ErrorActionPreference = 'Stop'
if (@($AgentChecks, $SettingsSmoke, $TrustCertificate).Where({ $_ }).Count -gt 1) { throw 'Choose one diagnostic or setup mode.' }
$bundleRoot = Join-Path $PSScriptRoot '.artifacts/Lexnip'
$launcher = Join-Path $bundleRoot 'Launch.ps1'
$requiredFiles = @($launcher, (Join-Path $bundleRoot 'app/OverlayPrototype.exe'), (Join-Path $bundleRoot 'Lexnip.Prototype.msix'))
if ($Build -or @($requiredFiles.Where({ -not (Test-Path -LiteralPath $_) })).Count -gt 0) {
    & (Join-Path $PSScriptRoot 'Build.ps1')
}
& $launcher -AgentChecks:$AgentChecks -SettingsSmoke:$SettingsSmoke -TrustCertificate:$TrustCertificate -NoWait:(-not ($AgentChecks -or $SettingsSmoke -or $TrustCertificate))
