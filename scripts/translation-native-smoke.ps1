param()
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$dotnetExe = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetExe)) { throw 'Install the verified local SDK with scripts/overlay.ps1 -AgentChecks first.' }
$env:DOTNET_ROOT = Split-Path $dotnetExe -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    & $dotnetExe build src/Lexnip.App/Lexnip.App.csproj -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Lexnip build failed.' }
    $exe = Join-Path $repoRoot 'src/Lexnip.App/bin/Release/net10.0-windows10.0.19041.0/win-x64/OverlayPrototype.exe'
    $process = Start-Process -FilePath $exe -ArgumentList '--translation-smoke' -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw 'Translation native check failed; read translation-native-smoke.txt and lexnip-diagnostics.log in the build directory.' }
    Get-Content (Join-Path (Split-Path $exe -Parent) 'translation-native-smoke.txt')
} finally { Pop-Location }
