param([switch]$AgentChecks, [switch]$Smoke, [switch]$SelectionSmoke, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$dotnetExe = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetExe)) { throw 'Run scripts/overlay.ps1 -AgentChecks to install the verified .NET SDK first.' }
$env:DOTNET_ROOT = Split-Path $dotnetExe -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    if (@($AgentChecks, $Smoke, $SelectionSmoke).Where({ $_ }).Count -gt 1) { throw 'Select only one diagnostic mode.' }
    if (-not $NoBuild) {
        & $dotnetExe build src/Lexnip.App/Lexnip.App.csproj -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Lexnip build failed.' }
    }
    # Retain the executable name in the existing verified sparse package manifest.
    $exe = Join-Path $repoRoot 'src/Lexnip.App/bin/Release/net10.0-windows10.0.19041.0/win-x64/OverlayPrototype.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'Build Lexnip before using -NoBuild.' }
    if (-not $AgentChecks) { & (Join-Path $PSScriptRoot 'identity.ps1') -ExternalLocation (Split-Path $exe -Parent) }
    $startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
    if ($AgentChecks) { $startArgs.ArgumentList = '--agent-checks' }
    if ($Smoke) { $startArgs.ArgumentList = '--smoke' }
    if ($SelectionSmoke) { $startArgs.ArgumentList = '--selection-smoke' }
    $process = Start-Process @startArgs
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -eq 2) { throw 'Lexnip or its prototype is already running. Quit that instance first.' }
    if ($process.ExitCode -ne 0) { throw 'Lexnip failed; read lexnip-diagnostics.log and the diagnostic report in the build directory.' }
} finally { Pop-Location }
