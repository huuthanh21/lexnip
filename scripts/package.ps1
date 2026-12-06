param([string]$OutputDirectory, [switch]$Development)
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
        & (Join-Path $repoRoot 'Build.ps1') -Development:$Development
        return
    }
    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    $OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
    $appDirectory = Join-Path $OutputDirectory 'app'
    $channel = if ($Development) { 'Development' } else { 'Release' }
    $configuration = if ($Development) { 'Debug' } else { 'Release' }
    & $dotnetExe publish src/Lexnip.App/Lexnip.App.csproj -c $configuration -p:LexnipChannel=$channel -o $appDirectory --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Lexnip publish failed.' }
    & (Join-Path $PSScriptRoot 'identity.ps1') -ExternalLocation $appDirectory -PrepareOnly -Development:$Development
    $identityDir = Join-Path $env:USERPROFILE $(if ($Development) { '.lexnip-dev/tooling/identity' } else { '.lexnip/tooling/identity' })
    Copy-Item -LiteralPath (Join-Path $identityDir 'Lexnip.msix') -Destination $OutputDirectory
    Copy-Item -LiteralPath (Join-Path $identityDir 'Lexnip-development.cer') -Destination $OutputDirectory
    & (Join-Path $PSScriptRoot 'check-icon.ps1') -BundleRoot $OutputDirectory
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'launch-package.ps1') -Destination (Join-Path $OutputDirectory 'Launch.ps1')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'deployment.ps1') -Destination $OutputDirectory
    if (-not $Development) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'install-package.ps1') -Destination (Join-Path $OutputDirectory 'Install.ps1')
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'uninstall-package.ps1') -Destination (Join-Path $OutputDirectory 'Uninstall.ps1')
        Copy-Item -LiteralPath (Join-Path $repoRoot 'Install.cmd') -Destination $OutputDirectory
    }
    $version = (Select-Xml -LiteralPath 'src/Lexnip.App/Lexnip.App.csproj' -XPath '/Project/PropertyGroup/Version').Node.InnerText
    [ordered]@{ application = 'Lexnip'; version = $version; channel = $channel; revision = $revision; builtAt = [DateTimeOffset]::Now.ToString('O');
        packageName = $(if ($Development) { 'Lexnip.Dev' } else { 'Lexnip.Prototype' }); packageVersion = '0.3.0.2';
        executable = $(if ($Development) { 'Lexnip.Dev.exe' } else { 'Lexnip.exe' }); defaultProvider = 'Antigravity'; definitionModel = 'gemini-3.8-flash-tiered';
        providerTransport = 'DirectOAuth'; definitionEffort = 'low'; translationModel = 'gemini-3.8-flash-tiered'; translationEffort = 'low';
        chatGptDefinitionModel = 'gpt-6-luna'; chatGptTranslationModel = 'gpt-6.1-sol' } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'build-info.json') -Encoding UTF8
    Write-Host "Prepared runtime bundle: $OutputDirectory"
    Write-Host 'Launch with: powershell -NoProfile -ExecutionPolicy Bypass -File <bundle>/Launch.ps1'
} finally { Pop-Location }
