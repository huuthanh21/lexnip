$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$dotnetExe = & (Join-Path $PSScriptRoot 'dotnet.ps1')
Push-Location $repoRoot
try {
    & $dotnetExe run --project tests/Lexnip.Connection.Checks/Lexnip.Connection.Checks.csproj -c Release --no-launch-profile
    if ($LASTEXITCODE -ne 0) { throw 'Connection checks failed; read tests/Lexnip.Connection.Checks/bin/Release/net10.0-windows/win-x64/agent-checks.txt.' }
} finally { Pop-Location }
