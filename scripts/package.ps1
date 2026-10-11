param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$dotnetExe = & (Join-Path $PSScriptRoot 'dotnet.ps1')
$env:DOTNET_ROOT = Split-Path $dotnetExe -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    $revision = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Build from the source Git checkout.' }
    if (-not $OutputDirectory) {
        & (Join-Path $repoRoot 'Build.ps1')
        return
    }
    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    $OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
    $appDirectory = Join-Path $OutputDirectory 'app'
    & $dotnetExe publish src/Lexnip.App/Lexnip.App.csproj -c Release -o $appDirectory --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Lexnip publish failed.' }
    & (Join-Path $PSScriptRoot 'identity.ps1') -ExternalLocation $appDirectory -PrepareOnly
    Copy-Item -LiteralPath (Join-Path $env:USERPROFILE '.lexnip/tooling/identity/Lexnip.msix') -Destination $OutputDirectory
    Copy-Item -LiteralPath (Join-Path $env:USERPROFILE '.lexnip/tooling/identity/Lexnip-development.cer') -Destination $OutputDirectory
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'launch-package.ps1') -Destination (Join-Path $OutputDirectory 'Launch.ps1')
    [ordered]@{ application = 'Lexnip'; version = '1.0.0'; revision = $revision; builtAt = [DateTimeOffset]::Now.ToString('O');
        packageIdentity = 'Lexnip.Prototype_0.2.0.0'; definitionModel = 'gpt-6-luna';
        definitionEffort = 'none'; translationModel = 'gpt-6.1-sol'; translationEffort = 'low' } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'build-info.json') -Encoding UTF8
    Write-Host "Prepared runtime bundle: $OutputDirectory"
    Write-Host 'Launch with: powershell -NoProfile -ExecutionPolicy Bypass -File <bundle>/Launch.ps1'
} finally { Pop-Location }
