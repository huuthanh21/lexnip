param([switch]$AgentChecks, [switch]$Smoke, [switch]$SettingsSmoke, [switch]$SelectionSmoke,
    [switch]$TrustCertificate, [switch]$NoWait)
$ErrorActionPreference = 'Stop'
if (@($AgentChecks, $Smoke, $SettingsSmoke, $SelectionSmoke, $TrustCertificate).Where({ $_ }).Count -gt 1) { throw 'Choose one diagnostic or setup mode.' }
if ($NoWait -and ($AgentChecks -or $Smoke -or $SettingsSmoke -or $SelectionSmoke)) { throw 'Diagnostic modes must wait for their result.' }
. (Join-Path $PSScriptRoot 'deployment.ps1')
if ($TrustCertificate) {
    $publicCertificate = Join-Path $PSScriptRoot 'Lexnip-development.cer'
    $certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($publicCertificate)
    if ($certificate.Subject -ne 'CN=Lexnip Development') { throw 'Unexpected development certificate.' }
    Import-Certificate -FilePath $publicCertificate -CertStoreLocation Cert:/LocalMachine/TrustedPeople | Out-Null
    return
}
$info = Get-LexnipBundleInfo $PSScriptRoot
$exe = Join-Path $PSScriptRoot ('app/' + $info.executable)
if (-not (Test-Path -LiteralPath $exe)) { throw 'Extract the complete Lexnip bundle before launch.' }
if (-not $AgentChecks) {
    if ($info.channel -eq 'Release' -and (Test-Path 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Uninstall/Lexnip')) {
        $installed = (Get-ItemProperty 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Uninstall/Lexnip').InstallLocation
        if ($installed -ne $PSScriptRoot) { throw 'Launch installed Lexnip from Start. Use Install.ps1 to update it, or Run.ps1 for development.' }
    }
    Register-LexnipBundle $PSScriptRoot
}
$startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
if ($AgentChecks) { $startArgs.ArgumentList = '--agent-checks' }
if ($Smoke) { $startArgs.ArgumentList = '--smoke' }
if ($SettingsSmoke) { $startArgs.ArgumentList = '--settings-smoke' }
if ($SelectionSmoke) { $startArgs.ArgumentList = '--selection-smoke' }
$process = Start-Process @startArgs
$null = $process.Handle
if ($NoWait -and -not $process.WaitForExit(1000)) { return }
$process.WaitForExit()
if ($process.ExitCode -eq 2) { throw 'Lexnip is busy. Quit this channel through the tray before running diagnostics.' }
if ($process.ExitCode -ne 0) { throw "Lexnip exited with an error. Read $env:USERPROFILE/$(if ($info.channel -eq 'Development') { '.lexnip-dev' } else { '.lexnip' })/logs/lexnip-diagnostics.log." }
if ($AgentChecks) {
    $activationProcess = Start-Process -FilePath $exe -ArgumentList '--activation-checks' -PassThru -WindowStyle Hidden
    $null = $activationProcess.Handle
    $activationProcess.WaitForExit()
    if ($activationProcess.ExitCode -ne 0) { throw 'Activation checks failed. Read app/activation-checks.txt in this bundle.' }
}
