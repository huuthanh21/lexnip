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
    $outputDirectory = Split-Path $exe -Parent
    Remove-Item -LiteralPath (Join-Path $outputDirectory 'translation-native-error.txt'), (Join-Path $outputDirectory 'translation-native-smoke.txt') -ErrorAction SilentlyContinue
    $process = Start-Process -FilePath $exe -ArgumentList '--translation-smoke' -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) {
        $diagnostic = Join-Path $outputDirectory 'translation-native-error.txt'
        if (Test-Path -LiteralPath $diagnostic) { Get-Content -LiteralPath $diagnostic }
        throw 'Translation native check failed; read lexnip-diagnostics.log in the build directory.'
    }
    Get-Content (Join-Path $outputDirectory 'translation-native-smoke.txt')
} finally { Pop-Location }
