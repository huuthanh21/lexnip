param(
    [switch]$Checks,
    [switch]$VerifyReuse,
    [switch]$Renew,
    [switch]$Smoke,
    [switch]$SignIn,
    [switch]$Probe,
    [string]$CandidateModel,
    [string]$ReasoningEffort,
    [string]$PreferredModel,
    [switch]$Translation,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$sdkDir = Join-Path $env:LOCALAPPDATA 'Lexnip/tooling/dotnet'
$dotnetExe = Join-Path $sdkDir 'dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnetExe)) { throw 'The local SDK from tickets 01–02 is missing. Run scripts/overlay.ps1 to establish tooling.' }
if (@($Checks, $VerifyReuse, $Smoke, $Probe).Where({ $_ }).Count -gt 1) { throw 'Choose one check mode.' }
if ($Renew -and -not $VerifyReuse) { throw '-Renew requires -VerifyReuse.' }
if ($SignIn -and ($Checks -or $VerifyReuse -or $Smoke -or $Probe)) { throw '-SignIn opens the normal check window.' }
if (($CandidateModel -or $Translation -or $ReasoningEffort) -and -not $Probe) { throw '-CandidateModel/-Translation/-ReasoningEffort require -Probe.' }
if ($CandidateModel -and $CandidateModel -notmatch '^[a-zA-Z0-9_.-]+$') { throw 'Use a model slug from the discovered catalog.' }
if ($PreferredModel -and ($Checks -or $VerifyReuse -or $Smoke -or $Probe)) { throw '-PreferredModel sets the check window candidate.' }
if ($PreferredModel -and $PreferredModel -notmatch '^[a-zA-Z0-9_.-]+$') { throw 'Use a discovered model slug.' }
if ($ReasoningEffort -and $ReasoningEffort -notin @('none', 'low', 'medium', 'high', 'xhigh', 'max')) { throw 'Use a documented reasoning setting.' }
$env:DOTNET_ROOT = $sdkDir
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
Push-Location $repoRoot
try {
    if (-not $NoBuild) {
        & $dotnetExe build prototypes/ConnectionPrototype/ConnectionPrototype.csproj -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Connection prototype build failed.' }
    }
    $exe = Join-Path $repoRoot 'prototypes/ConnectionPrototype/bin/Release/net10.0-windows/win-x64/ConnectionPrototype.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'Build the connection prototype first.' }
    $startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
    if ($Checks) { $startArgs.ArgumentList = '--checks' }
    if ($Smoke) { $startArgs.ArgumentList = '--smoke' }
    if ($SignIn) { $startArgs.ArgumentList = '--sign-in' }
    if ($PreferredModel) {
        $startArgs.ArgumentList = @('--preferred-model', $PreferredModel)
        if ($SignIn) { $startArgs.ArgumentList += '--sign-in' }
    }
    if ($VerifyReuse) { $startArgs.ArgumentList = '--verify-reuse'; if ($Renew) { $startArgs.ArgumentList = @('--verify-reuse', '--renew') } }
    if ($Probe) {
        $startArgs.ArgumentList = @('--probe')
        if ($CandidateModel) { $startArgs.ArgumentList += @('--model', $CandidateModel) }
        if ($ReasoningEffort) { $startArgs.ArgumentList += @('--effort', $ReasoningEffort) }
        if ($Translation) { $startArgs.ArgumentList += '--translation' }
    }
    Write-Host "Diagnostics: $(Join-Path (Split-Path $exe -Parent) 'connection-diagnostics.log')"
    $process = Start-Process @startArgs
    $null = $process.Handle
    $process.WaitForExit()
    if ($Checks) { Get-Content -LiteralPath (Join-Path (Split-Path $exe -Parent) 'agent-checks.txt') -Encoding UTF8 }
    if ($VerifyReuse -or $Smoke -or $Probe -or $process.ExitCode -ne 0) { Get-Content -LiteralPath (Join-Path (Split-Path $exe -Parent) 'last-check.txt') -Encoding UTF8 -ErrorAction SilentlyContinue }
    if ($process.ExitCode -ne 0) { throw "Connection check failed with exit code $($process.ExitCode)." }
} finally { Pop-Location }
