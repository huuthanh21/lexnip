$ErrorActionPreference = 'Stop'
$installed = Join-Path $env:LOCALAPPDATA 'Programs/Lexnip/Uninstall.ps1'
if (Test-Path -LiteralPath $installed) { & $installed }
else { Write-Host 'Lexnip is not installed.' }
