param([switch]$Build, [switch]$NoBuild, [switch]$AgentChecks, [switch]$SettingsSmoke,
    [switch]$Smoke, [switch]$SelectionSmoke, [switch]$TrustCertificate)
$ErrorActionPreference = 'Stop'
if ($Build -and $NoBuild) { throw 'Choose Build or NoBuild.' }
if (@($AgentChecks, $SettingsSmoke, $Smoke, $SelectionSmoke, $TrustCertificate).Where({ $_ }).Count -gt 1) { throw 'Choose one diagnostic or setup mode.' }
$bundleRoot = Join-Path $PSScriptRoot 'dist/Lexnip.Dev'
$launcher = Join-Path $bundleRoot 'Launch.ps1'
if (-not $NoBuild -and -not $TrustCertificate) {
    $exe = Join-Path $bundleRoot 'app/Lexnip.Dev.exe'
    $running = @(Get-Process -Name Lexnip.Dev -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })
    if ($running.Count -gt 0) {
        $request = Start-Process -FilePath $exe -ArgumentList '--quit' -PassThru -WindowStyle Hidden
        $null = $request.Handle
        if (-not $request.WaitForExit(7000)) { throw 'The development app did not accept the exit request.' }
        foreach ($process in $running) { if (-not $process.WaitForExit(7000)) { throw 'Quit the development app before rebuilding.' } }
    }
    & (Join-Path $PSScriptRoot 'Build.ps1') -Development
}
if (-not (Test-Path -LiteralPath $launcher)) { throw 'Build the development app first with Build.ps1 -Development.' }
& $launcher -AgentChecks:$AgentChecks -SettingsSmoke:$SettingsSmoke -Smoke:$Smoke -SelectionSmoke:$SelectionSmoke -TrustCertificate:$TrustCertificate -NoWait:(-not ($AgentChecks -or $SettingsSmoke -or $Smoke -or $SelectionSmoke -or $TrustCertificate))
