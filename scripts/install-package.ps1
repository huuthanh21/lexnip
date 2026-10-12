param([switch]$NoLaunch, [switch]$Uninstall)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'deployment.ps1')
$info = Get-LexnipBundleInfo $PSScriptRoot -SkipSignatureCheck:$Uninstall
if ($info.channel -ne 'Release') { throw 'Development builds cannot replace installed Lexnip.' }
$programs = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs'))
$installRoot = Join-Path $programs 'Lexnip'
$previousRoot = Join-Path $programs 'Lexnip.previous'
$stagingRoot = Join-Path $programs ('Lexnip.staging-' + [Guid]::NewGuid().ToString('N'))
$identityDir = Get-LexnipIdentityDirectory $info
$registryPath = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Lexnip'
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'Lexnip.lnk'
New-Item -ItemType Directory -Force -Path (Split-Path $identityDir -Parent) | Out-Null
$lease = [IO.File]::Open((Join-Path (Split-Path $identityDir -Parent) 'install.lock'), 'OpenOrCreate', 'ReadWrite', 'None')

function Assert-InstallPath([string]$Path) {
    $absolute = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($absolute) -ne $programs -or
        ([IO.Path]::GetFileName($absolute) -ne 'Lexnip' -and [IO.Path]::GetFileName($absolute) -notlike 'Lexnip.*')) {
        throw 'Install operation escaped the Programs directory.'
    }
}
function Remove-InstallDirectory([string]$Path) {
    Assert-InstallPath $Path
    if (Test-Path -LiteralPath $Path) { Remove-Item -LiteralPath $Path -Recurse -Force }
}
function Move-InstallDirectory([string]$Source, [string]$Destination) {
    Assert-InstallPath $Source; Assert-InstallPath $Destination
    Move-Item -LiteralPath $Source -Destination $Destination
}
function Stop-ReleaseApp {
    $running = @(Get-Process -Name Lexnip,OverlayPrototype -ErrorAction SilentlyContinue)
    if ($running.Count -eq 0) { return }
    $request = Start-Process -FilePath (Join-Path $PSScriptRoot 'app/Lexnip.exe') -ArgumentList '--quit' -PassThru -WindowStyle Hidden
    $null = $request.Handle
    if (-not $request.WaitForExit(7000)) { throw 'Lexnip did not accept the exit request. Quit it through the tray, then retry.' }
    foreach ($process in $running) {
        if (-not $process.WaitForExit(7000)) { throw 'Quit the older Lexnip through the tray, then retry installation.' }
    }
}
try {
    if (Test-Path -LiteralPath $installRoot) {
        $installedInfo = Get-LexnipBundleInfo $installRoot -SkipSignatureCheck
        if ($installedInfo.channel -ne 'Release') { throw 'The target folder is not an installed release.' }
    }
    Stop-ReleaseApp
    if ($Uninstall) {
        $record = Join-Path $identityDir 'external-location.txt'
        if ((Test-Path -LiteralPath $record) -and (Get-Content -LiteralPath $record -Raw).Trim() -eq (Join-Path $installRoot 'app')) {
            $package = Get-AppxPackage -Name $info.packageName
            if ($package) { Remove-AppxPackage -Package $package.PackageFullName }
            Remove-Item -LiteralPath $record -Force
            $cache = Join-Path $identityDir 'registered.msix'
            if (Test-Path -LiteralPath $cache) { Remove-Item -LiteralPath $cache -Force }
        }
        if (Test-Path -LiteralPath $shortcutPath) { Remove-Item -LiteralPath $shortcutPath -Force }
        [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($registryPath, $false)
        Remove-InstallDirectory $installRoot
        Remove-InstallDirectory $previousRoot
        Write-Host 'Lexnip uninstalled. Your settings, protected connection, and logs were preserved.'
        return
    }
    $sameLocation = [IO.Path]::GetFullPath($PSScriptRoot) -eq $installRoot
    $oldShortcut = if (Test-Path -LiteralPath $shortcutPath) { [IO.File]::ReadAllBytes($shortcutPath) } else { $null }
    $oldRegistry = @{}
    $oldKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($registryPath)
    if ($oldKey) {
        foreach ($name in $oldKey.GetValueNames()) { $oldRegistry[$name] = @($oldKey.GetValue($name), $oldKey.GetValueKind($name)) }
        $oldKey.Dispose()
    }
    $movedPrevious = $false; $promoted = $false
    try {
        if (-not $sameLocation) {
            New-Item -ItemType Directory -Force -Path $programs | Out-Null
            New-Item -ItemType Directory -Path $stagingRoot | Out-Null
            Get-ChildItem -LiteralPath $PSScriptRoot | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $stagingRoot -Recurse -Force }
            if (-not (Test-Path -LiteralPath (Join-Path $stagingRoot 'app/Lexnip.exe')) -or -not (Test-Path -LiteralPath (Join-Path $stagingRoot 'Lexnip.msix'))) { throw 'Incomplete release bundle.' }
            Remove-InstallDirectory $previousRoot
            if (Test-Path -LiteralPath $installRoot) { Move-InstallDirectory $installRoot $previousRoot; $movedPrevious = $true }
            Move-InstallDirectory $stagingRoot $installRoot; $promoted = $true
        }
        $exe = Join-Path $installRoot 'app/Lexnip.exe'
        $shell = New-Object -ComObject WScript.Shell
        $shortcut = $shell.CreateShortcut($shortcutPath)
        $shortcut.TargetPath = $exe; $shortcut.WorkingDirectory = Split-Path $exe -Parent
        $shortcut.IconLocation = "$exe,0"; $shortcut.Description = 'Look up English words on screen with Lexnip'
        $shortcut.Save()
        $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($registryPath)
        try {
            $uninstallCommand = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "' + (Join-Path $installRoot 'Uninstall.ps1') + '"'
            foreach ($entry in @{
                DisplayName = 'Lexnip'; DisplayVersion = $info.version; Publisher = 'Lexnip'; InstallLocation = $installRoot;
                DisplayIcon = "$exe,0"; UninstallString = $uninstallCommand; QuietUninstallString = $uninstallCommand
            }.GetEnumerator()) { $key.SetValue($entry.Key, $entry.Value) }
            $key.SetValue('NoModify', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
            $key.SetValue('NoRepair', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
        } finally { $key.Dispose() }
        # Identity is the final commit step; relocation restores its cached identity if registration fails.
        Register-LexnipBundle $installRoot
    } catch {
        $failure = $_
        if ($oldShortcut) { [IO.File]::WriteAllBytes($shortcutPath, $oldShortcut) }
        elseif (Test-Path -LiteralPath $shortcutPath) { Remove-Item -LiteralPath $shortcutPath -Force }
        [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($registryPath, $false)
        if ($oldRegistry.Count -gt 0) {
            $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($registryPath)
            try { foreach ($name in $oldRegistry.Keys) { $key.SetValue($name, $oldRegistry[$name][0], $oldRegistry[$name][1]) } }
            finally { $key.Dispose() }
        }
        if ($promoted) { Remove-InstallDirectory $installRoot }
        if ($movedPrevious) { Move-InstallDirectory $previousRoot $installRoot }
        throw $failure
    }
    Remove-InstallDirectory $previousRoot
    Write-Host "Lexnip $($info.version) installed for this user. Launch it from Start."
    if (-not $NoLaunch) { Start-Process -FilePath (Join-Path $installRoot 'app/Lexnip.exe') -WindowStyle Hidden }
} finally {
    try { Remove-InstallDirectory $stagingRoot } finally { $lease.Dispose() }
}
