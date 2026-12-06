param(
    [string]$Tag,
    [string]$Compiler = (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe')
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'src/Lexnip.App/Lexnip.App.csproj'
$version = (Select-Xml -LiteralPath $project -XPath '/Project/PropertyGroup/Version').Node.InnerText
if ($version -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') { throw 'Set a MAJOR.MINOR.PATCH version in Lexnip.App.csproj.' }
if ($Tag -and $Tag -cne "v$version") { throw "Release tag '$Tag' does not match the app version. Expected v$version." }
if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf)) { throw 'Install Inno Setup 6 or pass its ISCC.exe path with -Compiler.' }
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path

# Bundle Visual Studio's app-local redistributables so Setup does not need admin rights.
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) { throw 'Install Visual Studio Build Tools with Desktop development with C++.' }
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Install the Visual Studio x64 C++ build tools and redistributables.' }
$crt = Get-ChildItem -LiteralPath (Join-Path $vs 'VC/Redist/MSVC') -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $crt) { throw 'Visual Studio C++ redistributable files are missing.' }
$runtimeNames = @('msvcp140.dll', 'msvcp140_1.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')
$runtime = @(Get-ChildItem -Path (Join-Path $crt.FullName 'x64/Microsoft.VC*.CRT/*.dll') -File | Where-Object Name -in $runtimeNames)
if ($runtime.Count -ne $runtimeNames.Count) {
    throw 'The x64 C++ redistributable is incomplete.'
}

$staging = Join-Path $repo ('.artifacts/installer-' + [guid]::NewGuid().ToString('N'))
$app = Join-Path $staging 'app'
$output = Join-Path $repo 'dist/installers'
Push-Location $repo
try {
    $dotnet = & (Join-Path $PSScriptRoot 'dotnet.ps1')
    & $dotnet publish $project -c Release -p:LexnipChannel=Installer -o $app --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Lexnip publish failed.' }
    # OCR reads images, not video. Do not ship the optional FFmpeg plugin.
    Get-ChildItem -LiteralPath $app -Filter 'opencv_videoio_ffmpeg*.dll' -File | Remove-Item -Force
    $runtime | Copy-Item -Destination $app -Force
    & (Join-Path $PSScriptRoot 'prepare-installer-notices.ps1') -AppDirectory $app -AssetsFile (Join-Path $repo 'src/Lexnip.App/obj/Installer/project.assets.json')
    $terms = Join-Path $app 'ThirdPartyNotices/Setup-terms.txt'
    @(
        'Lexnip source code is licensed under MIT. The Microsoft components in this installer are subject to the following terms.'
        'Windows SDK projections: https://aka.ms/WinSDKLicenseURL'
        'Visual C++ runtime: https://visualstudio.microsoft.com/license-terms/'
        foreach ($package in @('Microsoft.WindowsAppSDK', 'Microsoft.WindowsAppSDK.DWrite', 'Microsoft.WindowsAppSDK.ML')) {
            Get-Content -LiteralPath (Join-Path $app "ThirdPartyNotices/$package/license.txt") -Raw
        }
    ) -join "`r`n`r`n" | Set-Content -LiteralPath $terms -Encoding UTF8
    & $Compiler /Qp "/DVersion=$version" "/DPayload=$app" "/DOutput=$staging" (Join-Path $PSScriptRoot 'Lexnip.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }
    $setup = Get-Item -LiteralPath (Join-Path $staging "Lexnip-$version-win-x64-Setup.exe")
    $fileVersion = $setup.VersionInfo
    if ("$($fileVersion.FileMajorPart).$($fileVersion.FileMinorPart).$($fileVersion.FileBuildPart)" -ne $version) {
        throw "Setup file version '$($fileVersion.FileVersion)' does not match $version."
    }
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    Move-Item -LiteralPath $setup.FullName -Destination $output -Force
    Write-Host "Setup ready: $(Join-Path $output $setup.Name)"
} finally {
    Pop-Location
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
}
