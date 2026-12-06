param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = 'Stop'
$setupPath = (Resolve-Path -LiteralPath $Setup).Path
$installRoot = Join-Path $env:LOCALAPPDATA 'Programs/Lexnip'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Lexnip.lnk'
$uninstallBase = 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Uninstall'
$uninstallKey = Join-Path $uninstallBase 'huuthanh21.Lexnip_is1'
if ((Test-Path -LiteralPath $installRoot, $shortcut, $uninstallKey, (Join-Path $uninstallBase 'Lexnip')) -contains $true) {
    throw 'Run installer checks on a clean Windows account, not alongside an existing installation.'
}
$report = Join-Path ([IO.Path]::GetTempPath()) ('lexnip-installer-' + [guid]::NewGuid().ToString('N') + '.json')

function Invoke-SetupCheck([string]$File, [string]$Arguments) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$(Split-Path $File -Leaf) exited with code $($process.ExitCode)." }
}

try {
    $silent = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
    $declined = Start-Process -FilePath $setupPath -ArgumentList $silent -Wait -PassThru
    if ($declined.ExitCode -eq 0 -or (Test-Path -LiteralPath $installRoot)) {
        throw 'Silent installation did not require acceptance of the setup terms.'
    }
    Invoke-SetupCheck $setupPath "$silent /ACCEPTTERMS=1"
    Invoke-SetupCheck $setupPath "$silent /ACCEPTTERMS=1"
    $app = Join-Path $installRoot 'app/Lexnip.exe'
    $entry = Get-ItemProperty -LiteralPath $uninstallKey
    $fileVersion = (Get-Item -LiteralPath $setupPath).VersionInfo
    $version = "$($fileVersion.FileMajorPart).$($fileVersion.FileMinorPart).$($fileVersion.FileBuildPart)"
    if (-not (Test-Path -LiteralPath $app) -or -not (Test-Path -LiteralPath $shortcut) -or
        $entry.DisplayVersion -ne $version -or (Get-Item -LiteralPath $app).VersionInfo.FileVersion -ne "$version.0") {
        throw 'Setup did not install Lexnip, its Start menu shortcut, and its versioned uninstall entry.'
    }
    $fixture = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../tests/ocr-corpus/ordinary.png')).Path
    Invoke-SetupCheck $app "--ocr-image `"$fixture`" `"$report`" --engine cpu"
    $result = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    if ($result.lines.words.text -notcontains 'detective') { throw 'The installed app did not recognize the fixture text.' }
} finally {
    if (Test-Path -LiteralPath $uninstallKey) {
        $uninstall = (Get-ItemProperty -LiteralPath $uninstallKey).UninstallString.Trim('"')
        Invoke-SetupCheck $uninstall $silent
    }
    if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report -Force }
}
if ((Test-Path -LiteralPath $installRoot, $shortcut, $uninstallKey) -contains $true) {
    throw 'Uninstall did not clean up the app, shortcut, and uninstall entry.'
}
Write-Host 'PASS setup, reinstall, offline OCR and uninstall.'
