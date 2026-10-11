param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$dotnetExe = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetExe)) { throw 'Install the verified local SDK with scripts/overlay.ps1 -AgentChecks first.' }
$env:DOTNET_ROOT = Split-Path $dotnetExe -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    $revision = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Build from the integration Git checkout.' }
    if (-not $OutputDirectory) { $OutputDirectory = Join-Path $repoRoot ('.artifacts/v1/' + $revision.Substring(0, 12)) }
    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    $OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
    $appDirectory = Join-Path $OutputDirectory 'app'
    & $dotnetExe publish src/Lexnip.App/Lexnip.App.csproj -c Release -o $appDirectory --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Lexnip publish failed.' }
    & (Join-Path $PSScriptRoot 'identity.ps1') -ExternalLocation $appDirectory -PrepareOnly
    Copy-Item -LiteralPath (Join-Path $repoRoot '.artifacts/identity/Lexnip.Prototype.msix') -Destination $OutputDirectory
    Copy-Item -LiteralPath (Join-Path $env:USERPROFILE '.lexnip/tooling/identity/Lexnip-development.cer') -Destination $OutputDirectory
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'launch-package.ps1') -Destination (Join-Path $OutputDirectory 'Launch.ps1')
    [ordered]@{ revision = $revision; builtAt = [DateTimeOffset]::Now.ToString('O');
        packageIdentity = 'Lexnip.Prototype_0.2.0.0'; definitionModel = 'gpt-6-luna';
        definitionEffort = 'none'; translationModel = 'gpt-6.1-sol'; translationEffort = 'low';
        finalHumanAcceptance = 'pending' } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'build-info.json') -Encoding UTF8
    Write-Host "Prepared runtime bundle: $OutputDirectory"
    Write-Host 'Launch with: powershell -NoProfile -ExecutionPolicy Bypass -File <bundle>/Launch.ps1'
} finally { Pop-Location }
