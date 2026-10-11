param([switch]$AgentChecks, [switch]$Smoke, [switch]$SelectionSmoke, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$dotnetExe = & (Join-Path $PSScriptRoot 'dotnet.ps1')
$env:DOTNET_ROOT = Split-Path $dotnetExe -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    if (@($AgentChecks, $Smoke, $SelectionSmoke).Where({ $_ }).Count -gt 1) { throw 'Select only one diagnostic mode.' }
    if (-not $NoBuild) {
        & $dotnetExe build src/Lexnip.App/Lexnip.App.csproj -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Lexnip build failed.' }
    }
    $exe = Join-Path $repoRoot 'src/Lexnip.App/bin/Release/net10.0-windows10.0.19041.0/win-x64/Lexnip.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'Build Lexnip before using -NoBuild.' }
    if (-not $AgentChecks) { & (Join-Path $PSScriptRoot 'identity.ps1') -ExternalLocation (Split-Path $exe -Parent) }
    $startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
    if ($AgentChecks) { $startArgs.ArgumentList = '--agent-checks' }
    if ($Smoke) { $startArgs.ArgumentList = '--smoke' }
    if ($SelectionSmoke) { $startArgs.ArgumentList = '--selection-smoke' }
    $process = Start-Process @startArgs
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -eq 2) { throw 'Lexnip is already running. Quit that instance first.' }
    if ($process.ExitCode -ne 0) { throw 'Lexnip failed; read lexnip-diagnostics.log and the diagnostic report in the build directory.' }
    if ($AgentChecks) {
        # Activation checks need their own native window class lifetime.
        $activationProcess = Start-Process -FilePath $exe -ArgumentList '--activation-checks' -PassThru -WindowStyle Hidden
        $null = $activationProcess.Handle
        $activationProcess.WaitForExit()
        if ($activationProcess.ExitCode -ne 0) { throw 'Activation checks failed; read activation-checks.txt in the build directory.' }
    }
} finally { Pop-Location }
