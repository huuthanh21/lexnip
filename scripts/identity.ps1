param([string]$ExternalLocation, [switch]$TrustCertificate, [switch]$PrepareOnly)
$ErrorActionPreference = 'Stop'
$identityDir = Join-Path $env:USERPROFILE '.lexnip/tooling/identity'
New-Item -ItemType Directory -Force -Path $identityDir | Out-Null
# Migrate our own non-secret registration metadata out of inherited AppData
# virtualization. Certificate keys remain in the Windows certificate store.
$legacyIdentityDir = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/identity'
foreach ($metadata in @('external-location.txt', 'Lexnip-development.cer')) {
    $destination = Join-Path $identityDir $metadata
    $legacy = Join-Path $legacyIdentityDir $metadata
    if (-not (Test-Path -LiteralPath $destination) -and (Test-Path -LiteralPath $legacy)) {
        Copy-Item -LiteralPath $legacy -Destination $destination
    }
}
if ($TrustCertificate) {
    $publicCert = Join-Path $identityDir 'Lexnip-development.cer'
    $certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($publicCert)
    if ($certificate.Subject -ne 'CN=Lexnip Development') { throw 'Unexpected certificate subject; refusing to import.' }
    Import-Certificate -FilePath $publicCert -CertStoreLocation Cert:/LocalMachine/TrustedPeople | Out-Null
    return
}
if (-not $ExternalLocation) { throw 'ExternalLocation is required for package registration.' }
$ExternalLocation = (Resolve-Path -LiteralPath $ExternalLocation).Path
$packageName = 'Lexnip.Prototype'
$existing = Get-AppxPackage -Name $packageName
$registeredExecutable = if ($existing) { (Get-AppxPackageManifest -Package $existing.PackageFullName).Package.Applications.Application.Executable } else { $null }
$registrationPath = Join-Path $identityDir 'external-location.txt'
if (-not $PrepareOnly -and $existing -and $existing.Version -eq '0.2.0.0' -and $registeredExecutable -eq 'Lexnip.exe' -and (Test-Path -LiteralPath $registrationPath) -and (Get-Content -LiteralPath $registrationPath -Raw).Trim() -eq $ExternalLocation) { return }
$packageDir = Join-Path $identityDir 'package'
New-Item -ItemType Directory -Force -Path (Join-Path $packageDir 'Assets') | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../src/Lexnip.App/Identity/AppxManifest.xml') -Destination $packageDir
# Package the same product icon used by the app and tray.
Add-Type -AssemblyName System.Drawing
$iconMaster = [System.Drawing.Image]::FromFile((Join-Path $ExternalLocation 'Assets/logo.png'))
$logo = New-Object System.Drawing.Bitmap 150,150
$graphics = [System.Drawing.Graphics]::FromImage($logo)
try {
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.DrawImage($iconMaster, 0, 0, 150, 150)
    $logo.Save((Join-Path $packageDir 'Assets/logo.png'))
} finally { $graphics.Dispose(); $logo.Dispose(); $iconMaster.Dispose() }
$sdkTools = Join-Path $env:USERPROFILE '.nuget/packages/microsoft.windows.sdk.buildtools/10.0.26100.4654/bin/10.0.26100.0/x64'
if (-not (Test-Path -LiteralPath (Join-Path $sdkTools 'makeappx.exe'))) { throw 'Windows SDK package tools missing; run Build.ps1 to restore them.' }
$cert = Get-ChildItem Cert:/CurrentUser/My | Where-Object { $_.Subject -eq 'CN=Lexnip Development' -and $_.NotAfter -gt (Get-Date).AddDays(7) } | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=Lexnip Development' -FriendlyName 'Lexnip local signing' -CertStoreLocation Cert:/CurrentUser/My -KeyUsage DigitalSignature -KeyExportPolicy NonExportable -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3','2.5.29.19={text}')
}
$publicCert = Join-Path $identityDir 'Lexnip-development.cer'
Export-Certificate -Cert $cert -FilePath $publicCert | Out-Null
Import-Certificate -FilePath $publicCert -CertStoreLocation Cert:/CurrentUser/TrustedPeople | Out-Null
$msix = Join-Path $identityDir 'Lexnip.msix'
& (Join-Path $sdkTools 'makeappx.exe') pack /o /d $packageDir /nv /p $msix
if ($LASTEXITCODE -ne 0) { throw 'Identity package build failed.' }
& (Join-Path $sdkTools 'signtool.exe') sign /fd SHA256 /sha1 $cert.Thumbprint /s My $msix
if ($LASTEXITCODE -ne 0) { throw 'Identity package signing failed.' }
if ($PrepareOnly) { Write-Host "Prepared signed identity: $msix"; return }
if ($existing) {
    # Windows refuses changing a sparse package's ExternalLocation in-place
    # (0x80073D0B). Reinstall the same signed family/application identity. This
    # changes registration only: build files and Lexnip's DPAPI store remain.
    if (-not (Test-Path -LiteralPath $registrationPath)) { throw 'Cannot relocate existing identity without its recorded rollback location.' }
    $previousLocation = (Get-Content -LiteralPath $registrationPath -Raw).Trim()
    if (-not (Test-Path -LiteralPath $previousLocation)) { throw 'Previous identity location is unavailable; refusing relocation without rollback.' }
    Remove-AppxPackage -Package $existing.PackageFullName
    try { Add-AppxPackage -Path $msix -ExternalLocation $ExternalLocation }
    catch {
        $relocationFailure = $_
        Add-AppxPackage -Path $msix -ExternalLocation $previousLocation
        throw $relocationFailure
    }
} else { Add-AppxPackage -Path $msix -ExternalLocation $ExternalLocation }
Set-Content -LiteralPath $registrationPath -Value $ExternalLocation
Write-Host 'Registered the Lexnip identity for the current user.'
