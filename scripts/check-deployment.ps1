# Isolated registration regressions: no Windows packages, desktop windows, or user data are changed.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'deployment.ps1')
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('Lexnip-deployment-check-' + [Guid]::NewGuid().ToString('N'))
$script:identity = Join-Path $fixture 'identity'
$script:existing = $null; $script:signature = 'Valid'; $script:failLocation = $null; $script:failCacheCommit = $false
$script:cacheSignature = 'Valid'
$script:adds = [Collections.Generic.List[string]]::new()
$script:removes = 0; $script:checks = 0
function Check([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAIL $Message" }
    $script:checks++; Write-Host "PASS $Message"
}
function Get-LexnipIdentityDirectory($Info) { $script:identity }
function Get-AuthenticodeSignature { param($LiteralPath) [pscustomobject]@{ Status = $(if ($LiteralPath -eq (Join-Path $script:identity 'registered.msix')) { $script:cacheSignature } else { $script:signature }) } }
function Get-AppxPackage { param($Name) $script:existing }
function Get-AppxPackageManifest {
    param($Package)
    [pscustomobject]@{ Package = [pscustomobject]@{ Applications = [pscustomobject]@{ Application = [pscustomobject]@{ Executable = 'Lexnip.exe' } } } }
}
function Remove-AppxPackage { param($Package) $script:removes++; $script:existing = $null }
function Add-AppxPackage {
    param($Path, $ExternalLocation, [switch]$ForceUpdateFromAnyVersion)
    $script:adds.Add($ExternalLocation)
    if ($script:failLocation -eq $ExternalLocation) { throw 'Synthetic registration failure.' }
    $manifest = Read-LexnipMsixManifest $Path
    $script:existing = [pscustomobject]@{ Name = $manifest.Package.Identity.Name; Version = [version]$manifest.Package.Identity.Version; PackageFullName = 'fixture-package' }
}
function Copy-Item {
    param($LiteralPath, $Destination, [switch]$Force)
    if ($script:failCacheCommit -and $Destination -eq (Join-Path $script:identity 'registered.msix')) { throw 'Synthetic metadata commit failure.' }
    Microsoft.PowerShell.Management\Copy-Item -LiteralPath $LiteralPath -Destination $Destination -Force:$Force
}
function Write-Bundle([string]$Path, [string]$Version = '0.3.0.0') {
    New-Item -ItemType Directory -Force -Path (Join-Path $Path 'app') | Out-Null
    [ordered]@{ application = 'Lexnip'; channel = 'Release'; executable = 'Lexnip.exe'; packageName = 'Lexnip.Prototype'; packageVersion = $Version } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Path 'build-info.json')
    $msix = Join-Path $Path 'Lexnip.msix'
    if (Test-Path -LiteralPath $msix) { Remove-Item -LiteralPath $msix -Force }
    $archive = [IO.Compression.ZipFile]::Open($msix, 'Create')
    try {
        $writer = New-Object IO.StreamWriter($archive.CreateEntry('AppxManifest.xml').Open())
        try { $writer.Write('<Package><Identity Name="Lexnip.Prototype" Version="' + $Version + '"/><Applications><Application Executable="Lexnip.exe"/></Applications></Package>') }
        finally { $writer.Dispose() }
    } finally { $archive.Dispose() }
}
function Reset-Registration([string]$Bundle) {
    New-Item -ItemType Directory -Force -Path $script:identity | Out-Null
    $script:existing = [pscustomobject]@{ Name = 'Lexnip.Prototype'; Version = [version]'0.3.0.0'; PackageFullName = 'fixture-package' }
    Set-Content -LiteralPath (Join-Path $script:identity 'external-location.txt') -Value (Join-Path $Bundle 'app')
    Microsoft.PowerShell.Management\Copy-Item -LiteralPath (Join-Path $Bundle 'Lexnip.msix') -Destination (Join-Path $script:identity 'registered.msix') -Force
    $script:removes = 0; $script:adds.Clear(); $script:failLocation = $null; $script:failCacheCommit = $false
}
try {
    Check ((Get-Module Microsoft.PowerShell.Security).Path -eq (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Security/Microsoft.PowerShell.Security.psd1')) 'signature checks use the security module from the current PowerShell installation'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $old = Join-Path $fixture 'old'; $new = Join-Path $fixture 'new'
    Write-Bundle $old; Write-Bundle $new
    Check ((Get-LexnipBundleInfo $new).packageName -eq 'Lexnip.Prototype') 'matching release bundle metadata is accepted'
    $script:signature = 'NotTrusted'
    try { $null = Get-LexnipBundleInfo $new; throw 'Untrusted signature was accepted.' }
    catch { Check ($_.Exception.Message -like '*signature is not trusted*') 'untrusted identity fails before deployment' }
    $script:signature = 'Valid'
    $metadata = Get-Content -LiteralPath (Join-Path $new 'build-info.json') -Raw | ConvertFrom-Json
    $metadata.executable = 'Lexnip.Dev.exe'; $metadata | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $new 'build-info.json')
    try { $null = Get-LexnipBundleInfo $new; throw 'Mixed channels were accepted.' }
    catch { Check ($_.Exception.Message -like '*Invalid Lexnip bundle metadata*') 'mixed development/release metadata is rejected' }
    Write-Bundle $new
    Register-LexnipBundle $new
    Check ($script:existing -and (Get-Content -LiteralPath (Join-Path $script:identity 'external-location.txt') -Raw).Trim() -eq (Join-Path $new 'app')) 'first registration records the external location and caches identity'
    $count = $script:adds.Count
    Register-LexnipBundle $new
    Check ($script:adds.Count -eq $count -and $script:removes -eq 0) 'repeated registration does not remove or reinstall the package'
    Reset-Registration $old; $script:failLocation = Join-Path $new 'app'
    try { Register-LexnipBundle $new; throw 'Synthetic failure was ignored.' }
    catch { Check ($_.Exception.Message -eq 'Synthetic registration failure.') 'relocation reports the original registration failure' }
    Check ($script:removes -eq 1 -and $script:adds.Count -eq 2 -and $script:adds[1] -eq (Join-Path $old 'app')) 'failed relocation restores the previous signed identity and location'
    Check ((Get-Content -LiteralPath (Join-Path $script:identity 'external-location.txt') -Raw).Trim() -eq (Join-Path $old 'app')) 'failed relocation preserves registration metadata'
    Reset-Registration $old; $script:failCacheCommit = $true
    try { Register-LexnipBundle $new; throw 'Synthetic failure was ignored.' }
    catch { Check ($_.Exception.Message -eq 'Synthetic metadata commit failure.') 'metadata commit errors are surfaced' }
    Check ($script:removes -eq 2 -and $script:adds.Count -eq 2 -and $script:adds[1] -eq (Join-Path $old 'app')) 'metadata failure after registration restores the old package'
    Reset-Registration $old
    Set-Content -LiteralPath (Join-Path $script:identity 'external-location.txt') -Value (Join-Path $fixture 'missing')
    try { Register-LexnipBundle $new; throw 'Unsafe relocation was accepted.' }
    catch { Check ($_.Exception.Message -like '*cannot be restored*' -and $script:removes -eq 0) 'missing rollback location is rejected before removing identity' }
    Reset-Registration $old; Write-Bundle $new '0.4.0.0'
    Microsoft.PowerShell.Management\Copy-Item -LiteralPath (Join-Path $new 'Lexnip.msix') -Destination (Join-Path $script:identity 'registered.msix') -Force
    try { Register-LexnipBundle $new; throw 'Wrong rollback identity was accepted.' }
    catch { Check ($_.Exception.Message -like '*cached identity does not match*' -and $script:removes -eq 0) 'wrong cached package version is rejected before relocation' }
    Write-Bundle $new; Reset-Registration $old; $script:cacheSignature = 'NotTrusted'
    try { Register-LexnipBundle $new; throw 'Untrusted rollback identity was accepted.' }
    catch { Check ($_.Exception.Message -like '*cached identity is no longer trusted*' -and $script:removes -eq 0) 'untrusted rollback package is rejected before changing identity' }
    $script:cacheSignature = 'Valid'
    Write-Bundle $new; Reset-Registration $new; Write-Bundle $new '0.4.0.0'
    Register-LexnipBundle $new
    Check ($script:removes -eq 0 -and $script:existing.Version -eq [version]'0.4.0.0') 'in-place identity upgrades retain registration and Windows startup state'
    Write-Host "$script:checks deployment assertions passed. Isolated files and mocked Windows registration only."
} finally {
    $absolute = [IO.Path]::GetFullPath($fixture)
    if ([IO.Path]::GetDirectoryName($absolute) -ne [IO.Path]::GetTempPath().TrimEnd('\') -or [IO.Path]::GetFileName($absolute) -notlike 'Lexnip-deployment-check-*') { throw 'Check cleanup escaped its temporary fixture.' }
    if (Test-Path -LiteralPath $absolute) { Remove-Item -LiteralPath $absolute -Recurse -Force }
}
