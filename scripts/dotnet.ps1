$ErrorActionPreference = 'Stop'
$sdkDirectory = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet'
$dotnetExe = Join-Path $sdkDirectory 'dotnet.exe'
$version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot '../global.json') -Raw | ConvertFrom-Json).sdk.version
$sdk = Join-Path $sdkDirectory "sdk/$version/dotnet.dll"
if (-not (Test-Path -LiteralPath $dotnetExe) -or -not (Test-Path -LiteralPath $sdk)) {
    $toolDirectory = Split-Path $sdkDirectory -Parent
    New-Item -ItemType Directory -Force -Path $toolDirectory | Out-Null
    $installer = Join-Path $toolDirectory 'dotnet-install.ps1'
    Write-Host "Installing .NET SDK $version locally..."
    Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
    & $installer -Version $version -InstallDir $sdkDirectory -NoPath | Out-Host
    if (-not (Test-Path -LiteralPath $dotnetExe) -or -not (Test-Path -LiteralPath $sdk)) { throw 'Local .NET SDK setup did not complete.' }
}
$env:DOTNET_ROOT = $sdkDirectory
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$dotnetExe
