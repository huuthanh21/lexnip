param(
    [switch]$AgentChecks,
    [switch]$WinUIProbe,
    [switch]$Smoke,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$sdkDir = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet'
$dotnetExe = Join-Path $sdkDir 'dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetExe)) {
    $toolDir = Split-Path $sdkDir -Parent
    New-Item -ItemType Directory -Force -Path $toolDir | Out-Null
    $installer = Join-Path $toolDir 'dotnet-install.ps1'
    Write-Host 'Installing .NET SDK 10.0.401 locally (no administrator required)...'
    Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
    & $installer -Version '10.0.401' -InstallDir $sdkDir -NoPath
}
$env:DOTNET_ROOT = $sdkDir
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    if (-not $NoBuild) {
        & $dotnetExe build prototypes/OverlayPrototype/OverlayPrototype.csproj -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Prototype build failed.' }
    }
    $exe = Join-Path $repoRoot 'prototypes/OverlayPrototype/bin/Release/net10.0-windows10.0.19041.0/win-x64/OverlayPrototype.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'No prototype build exists; run without -NoBuild.' }
    if (@($AgentChecks, $WinUIProbe, $Smoke).Where({ $_ }).Count -gt 1) { throw 'Select only one diagnostic mode.' }
    $startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
    if ($AgentChecks) { $startArgs.ArgumentList = '--agent-checks' }
    if ($WinUIProbe) { $startArgs.ArgumentList = '--winui-probe' }
    if ($Smoke) { $startArgs.ArgumentList = '--smoke' }
    Write-Host "Diagnostics: $env:LOCALAPPDATA/Lexnip/prototype/overlay.log"
    $process = Start-Process @startArgs
    $process.WaitForExit()
    if ($process.ExitCode -eq 2) { throw 'The prototype is already running. Quit that instance first.' }
    if ($process.ExitCode -ne 0) { throw "Prototype exited with code $($process.ExitCode). Read the diagnostics log." }
} finally { Pop-Location }
