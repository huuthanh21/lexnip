param(
    [switch]$NoBuild,
    [ValidateSet('Light', 'Dark')][string]$Theme = 'Light',
    [double]$Scale = 1.25,
    [switch]$CollapsedVietnamese,
    [string]$AccentHex,
    [string]$GameImage,
    [int]$PanelRight = 1260,
    [int]$PanelBottom = 592
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

if (-not $NoBuild) {
    & (Join-Path $repoRoot 'Build.ps1') -Development
}

$appDir = Join-Path $repoRoot 'dist\Lexnip.Dev\app'
if (-not (Test-Path (Join-Path $appDir 'Lexnip.Dev.dll'))) {
    throw "Development bundle not found at '$appDir'. Run without -NoBuild first."
}

$wesnothUrl = 'https://www.wesnoth.org/images/sshots/wesnoth-1.18.0-5.jpg'
if (-not $GameImage) {
    $cacheDir = Join-Path $env:LOCALAPPDATA 'Lexnip\tooling\readme-images'
    New-Item -ItemType Directory -Force -Path $cacheDir | Out-Null
    $GameImage = Join-Path $cacheDir 'wesnoth-1.18.0-5.jpg'
    if (-not (Test-Path $GameImage)) {
        Write-Host "Downloading Wesnoth reference screenshot to $GameImage..."
        Invoke-WebRequest -Uri $wesnothUrl -OutFile $GameImage
    }
}
elseif (-not (Test-Path $GameImage)) {
    throw "Game screenshot not found: $GameImage"
}

if (-not $AccentHex) {
    $AccentHex = if ($Theme -eq 'Dark') { '60B3FF' } else { '005FB8' }
}

$dotnet = & (Join-Path $PSScriptRoot 'dotnet.ps1')
$workDir = Join-Path ([IO.Path]::GetTempPath()) ('lexnip-readme-images-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $workDir | Out-Null

try {
    $csproj = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="OpenCvSharp"><HintPath>$appDir\OpenCvSharp.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="Lexnip.Connection"><HintPath>$appDir\Lexnip.Connection.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="Lexnip.Dev"><HintPath>$appDir\Lexnip.Dev.dll</HintPath><Private>false</Private></Reference>
  </ItemGroup>
</Project>
"@
    Set-Content -LiteralPath (Join-Path $workDir 'ReadmeImages.csproj') -Value $csproj -Encoding UTF8
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'update-readme-images.cs') -Destination (Join-Path $workDir 'Program.cs')

    $lookupOut = Join-Path $repoRoot 'docs\images\lookup.webp'
    $contextOut = Join-Path $repoRoot 'docs\images\context-translation.webp'

    & $dotnet run --project (Join-Path $workDir 'ReadmeImages.csproj') -- `
        $appDir `
        $GameImage `
        $lookupOut `
        $contextOut `
        $Theme `
        $Scale.ToString([Globalization.CultureInfo]::InvariantCulture) `
        (-not $CollapsedVietnamese).ToString() `
        $AccentHex `
        $PanelRight.ToString() `
        $PanelBottom.ToString()

    if ($LASTEXITCODE -ne 0) {
        throw "README image generator failed with exit code $LASTEXITCODE."
    }
}
finally {
    if (Test-Path $workDir) {
        Remove-Item -LiteralPath $workDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
