# Shared by the portable launcher and the installed-bundle installer. No SDK is required.
# A Windows PowerShell child can inherit PowerShell 7's module search path.
Import-Module (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Security/Microsoft.PowerShell.Security.psd1')

function Read-LexnipMsixManifest([string]$Path) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $entry = $archive.GetEntry('AppxManifest.xml')
        if (-not $entry) { throw 'The identity package has no manifest.' }
        $reader = New-Object IO.StreamReader($entry.Open())
        try { return [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $archive.Dispose() }
}
function Get-LexnipBundleInfo([string]$BundleRoot, [switch]$SkipSignatureCheck) {
    $info = Get-Content -LiteralPath (Join-Path $BundleRoot 'build-info.json') -Raw | ConvertFrom-Json
    if ($info.application -ne 'Lexnip' -or $info.channel -notin @('Release', 'Development') -or
        $info.executable -ne $(if ($info.channel -eq 'Development') { 'Lexnip.Dev.exe' } else { 'Lexnip.exe' }) -or
        $info.packageName -ne $(if ($info.channel -eq 'Development') { 'Lexnip.Dev' } else { 'Lexnip.Prototype' })) {
        throw 'Invalid Lexnip bundle metadata.'
    }
    $msix = Join-Path $BundleRoot 'Lexnip.msix'
    $manifest = Read-LexnipMsixManifest $msix
    if ($manifest.Package.Identity.Name -ne $info.packageName -or $manifest.Package.Identity.Version -ne $info.packageVersion -or
        $manifest.Package.Applications.Application.Executable -ne $info.executable) { throw 'Bundle metadata does not match its signed identity.' }
    if (-not $SkipSignatureCheck -and (Get-AuthenticodeSignature -LiteralPath $msix).Status -ne 'Valid') {
        throw 'The Lexnip identity signature is not trusted. For a personal build, explicitly trust its development certificate with Install.ps1 -TrustCertificate (or Run.ps1 -TrustCertificate for dev) in an elevated PowerShell.'
    }
    return $info
}
function Get-LexnipIdentityDirectory($Info) {
    Join-Path $env:USERPROFILE $(if ($Info.channel -eq 'Development') { '.lexnip-dev/tooling/identity' } else { '.lexnip/tooling/identity' })
}
function Register-LexnipBundle([string]$BundleRoot) {
    $info = Get-LexnipBundleInfo $BundleRoot
    $location = (Resolve-Path -LiteralPath (Join-Path $BundleRoot 'app')).Path
    $msix = Join-Path $BundleRoot 'Lexnip.msix'
    $identityDir = Get-LexnipIdentityDirectory $info
    New-Item -ItemType Directory -Force -Path $identityDir | Out-Null
    $record = Join-Path $identityDir 'external-location.txt'
    $cache = Join-Path $identityDir 'registered.msix'
    $existing = Get-AppxPackage -Name $info.packageName
    $previous = if (Test-Path -LiteralPath $record) { (Get-Content -LiteralPath $record -Raw).Trim() } else { $null }
    $executable = if ($existing) { (Get-AppxPackageManifest -Package $existing.PackageFullName).Package.Applications.Application.Executable } else { $null }
    if ($existing -and $previous -eq $location -and $executable -eq $info.executable -and $existing.Version -eq $info.packageVersion) {
        if (-not (Test-Path -LiteralPath $cache)) { Copy-Item -LiteralPath $msix -Destination $cache }
        return
    }
    $relocating = $existing -and ($previous -ne $location -or $executable -ne $info.executable)
    $changingIdentity = $existing -and ($relocating -or $existing.Version -ne $info.packageVersion)
    $oldCache = if (Test-Path -LiteralPath $cache) { [IO.File]::ReadAllBytes($cache) } else { $null }
    if ($changingIdentity) {
        if (-not $previous -or -not (Test-Path -LiteralPath $previous) -or -not (Test-Path -LiteralPath $cache)) {
            throw 'The previous OCR registration cannot be restored. Repair its recorded location before relocating Lexnip.'
        }
        $rollbackManifest = Read-LexnipMsixManifest $cache
        if ($rollbackManifest.Package.Identity.Name -ne $info.packageName -or $rollbackManifest.Package.Identity.Version -ne $existing.Version.ToString()) {
            throw 'The cached identity does not match the installed version; relocation cannot be rolled back safely.'
        }
        if ((Get-AuthenticodeSignature -LiteralPath $cache).Status -ne 'Valid') {
            throw 'The cached identity is no longer trusted; preserve the current registration and repair its rollback package first.'
        }
    }
    if ($relocating) { Remove-AppxPackage -Package $existing.PackageFullName }
    $added = $false
    try {
        Add-AppxPackage -Path $msix -ExternalLocation $location
        $added = $true
        Copy-Item -LiteralPath $msix -Destination $cache -Force
        Set-Content -LiteralPath $record -Value $location
    }
    catch {
        $failure = $_
        if ($oldCache) { [IO.File]::WriteAllBytes($cache, $oldCache) }
        elseif (Test-Path -LiteralPath $cache) { Remove-Item -LiteralPath $cache -Force }
        if ($relocating) {
            if ($added) { Get-AppxPackage -Name $info.packageName | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName } }
            Add-AppxPackage -Path $cache -ExternalLocation $previous
        } elseif ($added -and $existing -and $oldCache) {
            Add-AppxPackage -Path $cache -ExternalLocation $previous -ForceUpdateFromAnyVersion
        } elseif ($added -and -not $existing) {
            Get-AppxPackage -Name $info.packageName | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName }
        }
        if ($previous) { Set-Content -LiteralPath $record -Value $previous }
        elseif (Test-Path -LiteralPath $record) { Remove-Item -LiteralPath $record -Force }
        throw $failure
    }
}
