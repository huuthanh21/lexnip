param([switch]$AgentChecks, [switch]$Smoke, [switch]$SettingsSmoke, [switch]$TrustCertificate, [switch]$NoWait)
$ErrorActionPreference = 'Stop'
if (@($AgentChecks, $Smoke, $SettingsSmoke, $TrustCertificate).Where({ $_ }).Count -gt 1) { throw 'Choose one diagnostic or setup mode.' }
if ($NoWait -and ($AgentChecks -or $Smoke -or $SettingsSmoke)) { throw 'Diagnostic modes must wait for their result.' }
$bundleRoot = $PSScriptRoot
$appDirectory = Join-Path $bundleRoot 'app'
$exe = Join-Path $appDirectory 'Lexnip.exe'
$msix = Join-Path $bundleRoot 'Lexnip.msix'
if (-not (Test-Path -LiteralPath $exe) -or -not (Test-Path -LiteralPath $msix)) { throw 'Extract the complete Lexnip bundle before launch.' }
if ($TrustCertificate) {
    # This explicitly requested setup step needs an elevated PowerShell window.
    $publicCertificate = Join-Path $bundleRoot 'Lexnip-development.cer'
    $certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($publicCertificate)
    if ($certificate.Subject -ne 'CN=Lexnip Development') { throw 'Unexpected development certificate.' }
    Import-Certificate -FilePath $publicCertificate -CertStoreLocation Cert:/LocalMachine/TrustedPeople | Out-Null
    return
}
if (-not $AgentChecks) {
    $appDirectory = (Resolve-Path -LiteralPath $appDirectory).Path
    $identityDirectory = Join-Path $env:USERPROFILE '.lexnip/tooling/identity'
    New-Item -ItemType Directory -Force -Path $identityDirectory | Out-Null
    $registrationPath = Join-Path $identityDirectory 'external-location.txt'
    $existing = Get-AppxPackage -Name 'Lexnip.Prototype'
    $registeredExecutable = if ($existing) { (Get-AppxPackageManifest -Package $existing.PackageFullName).Package.Applications.Application.Executable } else { $null }
    $previousLocation = if (Test-Path -LiteralPath $registrationPath) { (Get-Content -LiteralPath $registrationPath -Raw).Trim() } else { $null }
    if (-not $existing -or $previousLocation -ne $appDirectory -or $registeredExecutable -ne 'Lexnip.exe') {
        if ($existing) {
            if (-not $previousLocation -or -not (Test-Path -LiteralPath $previousLocation)) {
                throw 'The previous Lexnip package location is unavailable. Run scripts/lexnip.ps1 from the source checkout to repair its recorded development location first.'
            }
            Remove-AppxPackage -Package $existing.PackageFullName
            try { Add-AppxPackage -Path $msix -ExternalLocation $appDirectory }
            catch {
                $registrationFailure = $_
                Add-AppxPackage -Path $msix -ExternalLocation $previousLocation
                throw $registrationFailure
            }
        } else { Add-AppxPackage -Path $msix -ExternalLocation $appDirectory }
        Set-Content -LiteralPath $registrationPath -Value $appDirectory
    }
}
$startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
if ($AgentChecks) { $startArgs.ArgumentList = '--agent-checks' }
if ($Smoke) { $startArgs.ArgumentList = '--smoke' }
if ($SettingsSmoke) { $startArgs.ArgumentList = '--settings-smoke' }
$process = Start-Process @startArgs
$null = $process.Handle
if ($NoWait -and -not $process.WaitForExit(1000)) { return }
$process.WaitForExit()
if ($process.ExitCode -eq 2) { throw 'Lexnip is already running. Quit it through the tray before relaunching.' }
if ($process.ExitCode -ne 0) { throw 'Lexnip exited with an error. Read app/lexnip-diagnostics.log in this bundle.' }
if ($AgentChecks) {
    $activationProcess = Start-Process -FilePath $exe -ArgumentList '--activation-checks' -PassThru -WindowStyle Hidden
    $null = $activationProcess.Handle
    $activationProcess.WaitForExit()
    if ($activationProcess.ExitCode -ne 0) { throw 'Activation checks failed. Read app/activation-checks.txt in this bundle.' }
}
