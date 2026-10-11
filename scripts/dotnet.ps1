$ErrorActionPreference = 'Stop'
$sdkDirectory = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet'
$dotnetExe = Join-Path $sdkDirectory 'dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetExe)) {
    $toolDirectory = Split-Path $sdkDirectory -Parent
    New-Item -ItemType Directory -Force -Path $toolDirectory | Out-Null
    $installer = Join-Path $toolDirectory 'dotnet-install.ps1'
    Write-Host 'Installing .NET SDK 10.0.401 locally...'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
    & $installer -Version '10.0.401' -InstallDir $sdkDirectory -NoPath | Out-Host
    if (-not (Test-Path -LiteralPath $dotnetExe)) { throw 'Local .NET SDK setup did not complete.' }
}
$env:DOTNET_ROOT = $sdkDirectory
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$dotnetExe
