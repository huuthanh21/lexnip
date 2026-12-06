param(
    [Parameter(Mandatory)][string]$AppDirectory,
    [Parameter(Mandatory)][string]$AssetsFile
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Utility/Microsoft.PowerShell.Utility.psd1')
$repoRoot = Split-Path $PSScriptRoot -Parent
$AppDirectory = (Resolve-Path -LiteralPath $AppDirectory).Path
$assets = Get-Content -LiteralPath $AssetsFile -Raw | ConvertFrom-Json
$deps = Get-Content -LiteralPath (Join-Path $AppDirectory 'Lexnip.deps.json') -Raw | ConvertFrom-Json
$packageFolders = $assets.packageFolders.PSObject.Properties.Name
$noticeDirectory = Join-Path $AppDirectory 'ThirdPartyNotices'

function Get-PackageDirectory([string]$PackagePath) {
    foreach ($folder in $packageFolders) {
        $candidate = Join-Path $folder $PackagePath
        if (Test-Path -LiteralPath $candidate -PathType Container) { return $candidate }
    }
    throw "Restored NuGet package not found: $PackagePath"
}

$runtimePacks = $deps.libraries.PSObject.Properties.Name | Where-Object { $_ -like 'runtimepack.*' }
$coreRuntime = $runtimePacks | Where-Object { $_ -like 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64/*' } | Select-Object -First 1
if (-not $coreRuntime) { throw 'The installer payload does not contain the self-contained .NET win-x64 runtime.' }
$coreDirectory = Get-PackageDirectory ($coreRuntime.Substring('runtimepack.'.Length).ToLowerInvariant())
$coreLicense = Get-Content -LiteralPath (Join-Path $coreDirectory 'LICENSE.TXT') -Raw
$permissionOffset = $coreLicense.IndexOf('Permission is hereby granted,', [StringComparison]::Ordinal)
if ($permissionOffset -lt 0) { throw 'The .NET runtime package does not contain the expected MIT license.' }
$mitPermission = $coreLicense.Substring($permissionOffset).TrimEnd()

$ocrDirectory = Join-Path $AppDirectory 'Assets/Ocr'
foreach ($file in @('NOTICE.txt', 'LICENSE-OpenCvSharp.txt', 'LICENSE-OpenCV.txt')) {
    if (-not (Test-Path -LiteralPath (Join-Path $ocrDirectory $file) -PathType Leaf)) {
        throw "The installer payload is missing Assets/Ocr/$file."
    }
}
if (Get-ChildItem -LiteralPath $AppDirectory -Filter 'opencv_videoio_ffmpeg*.dll' -File -Recurse) {
    throw 'Exclude the OpenCV FFmpeg videoio plugin before staging installer notices.'
}

Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $AppDirectory

# Keep build-supplied native components that do not appear in Lexnip.deps.json.
$packagePaths = @($assets.libraries.PSObject.Properties | Where-Object {
    $_.Value.type -eq 'package' -and $_.Name -notlike 'Microsoft.Windows.SDK.BuildTools*'
} | ForEach-Object { $_.Value.path })
$packagePaths += @($runtimePacks | ForEach-Object { $_.Substring('runtimepack.'.Length).ToLowerInvariant() })
$ocrNotice = Get-Content -LiteralPath (Join-Path $ocrDirectory 'NOTICE.txt') -Raw
foreach ($packagePath in ($packagePaths | Sort-Object -Unique)) {
    $id, $version = $packagePath -split '/'
    if ($id -in @('OpenCvSharp4', 'OpenCvSharp4.runtime.win')) {
        if (-not $ocrNotice.Contains("OpenCvSharp ${version}:")) {
            throw "Assets/Ocr/NOTICE.txt does not cover $packagePath."
        }
        if ($id -eq 'OpenCvSharp4.runtime.win') {
            $native = Join-Path $AppDirectory 'OpenCvSharpExtern.dll'
            if ($version -ne '4.13.0.20260627' -or
                (Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash -ne '41E6A418637B7992814A668272E3197306F75C01B151DDB24AC2DE183FB9C3F3') {
                throw 'Review docs/opencv-third-party-notices.txt for the published OpenCvSharpExtern.dll.'
            }
            $destination = Join-Path $noticeDirectory 'OpenCvSharp4.runtime.win'
            New-Item -ItemType Directory -Force -Path $destination | Out-Null
            Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/opencv-third-party-notices.txt') -Destination (Join-Path $destination 'ThirdPartyNotices.txt')
        }
        continue
    }

    $packageDirectory = Get-PackageDirectory $packagePath
    $nuspec = [xml](Get-Content -LiteralPath (Join-Path $packageDirectory "$id.nuspec") -Raw)
    $metadata = $nuspec.package.metadata
    $destination = Join-Path $noticeDirectory $metadata.id
    New-Item -ItemType Directory -Force -Path $destination | Out-Null

    $files = @(Get-ChildItem -LiteralPath $packageDirectory -File | Where-Object {
        $_.Name -match '^(license|notice|third[-_ ]?party[-_ ]?notices?|copyright|copying)([-_ ].*)?(\.(txt|md|rtf|html))?$'
    } | ForEach-Object { $_.FullName })
    if ($metadata.license.type -eq 'file') {
        $files += Join-Path $packageDirectory $metadata.license.'#text'
    }
    foreach ($file in ($files | Sort-Object -Unique)) {
        Copy-Item -LiteralPath $file -Destination $destination
    }

    if ($metadata.license.type -eq 'file' -or ($files | Where-Object { (Split-Path $_ -Leaf) -match '^license' })) {
        continue
    }
    if ($metadata.license.type -eq 'expression' -and $metadata.license.'#text' -eq 'MIT' -and $metadata.copyright) {
        $copyright = $metadata.copyright
        if ($metadata.repository.url -eq 'https://github.com/dotnet/dotnet') {
            $copyright = "Copyright (c) .NET Foundation and Contributors`r`n$copyright"
        }
        if ($metadata.id -like 'SharpGen.Runtime*') {
            # Preserve the source license's copyright as well as the updated package attribution.
            $copyright = "Copyright (c) 2010-2017 Alexandre Mutel, 2017 Jeremy Koritzinsky`r`n$copyright"
        }
        "The MIT License (MIT)`r`n`r`n$copyright`r`n`r`n$mitPermission" |
            Set-Content -LiteralPath (Join-Path $destination 'LICENSE.txt') -Encoding UTF8
        continue
    }
    if ($metadata.id -eq 'Microsoft.Windows.SDK.NET.Ref' -and $metadata.licenseUrl) {
        # This targeting pack contains redistributable assemblies but only links to the Windows SDK terms.
        "$($metadata.id) $($metadata.version)`r`n$($metadata.copyright)`r`n`r`nWindows SDK license: $($metadata.licenseUrl)" |
            Set-Content -LiteralPath (Join-Path $destination 'LICENSE-URL.txt') -Encoding UTF8
        continue
    }
    throw "No local license text for $packagePath. Review the package before redistribution."
}
