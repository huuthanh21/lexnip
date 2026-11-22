# Throwaway probe for controller activation and focus isolation. Not part of Lexnip.
param(
    [string]$Buttons = 'Guide',
    [ValidateRange(1, 600)][int]$TimeoutSeconds = 60,
    [switch]$NativeFocusWindow,
    [ValidateRange(0, 1000)][int]$FocusDelayMs = 0,
    [switch]$WindowedHost,
    [ValidateSet('None', 'NoWindow', 'HiddenWindow', 'AttachHost')][string]$ConsoleMode = 'None',
    [switch]$WorkerThread,
    [switch]$GrantFocusToDev,
    [switch]$HiddenGrantHost
)

$ErrorActionPreference = 'Stop'
if (($ConsoleMode -ne 'None' -or $WorkerThread) -and -not $WindowedHost) {
    throw 'Use -ConsoleMode and -WorkerThread with -WindowedHost.'
}
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$source = Join-Path $PSScriptRoot 'controller-isolation-probe.cs'
$assemblies = 'System.Windows.Forms', 'System.Drawing'
if ($HiddenGrantHost -and -not $GrantFocusToDev) { throw 'Use -HiddenGrantHost with -GrantFocusToDev.' }
if ($GrantFocusToDev) {
    if ($WindowedHost -or $NativeFocusWindow -or $FocusDelayMs -or $Buttons -ne 'Guide') {
        throw 'The focus grant test uses Guide in the PowerShell host.'
    }
    $devExe = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../dist/Lexnip.Dev/app/Lexnip.Dev.exe'))
    $dev = @(Get-Process -Name Lexnip.Dev -ErrorAction SilentlyContinue | Where-Object Path -eq $devExe)
    if ($dev.Count -ne 1) { throw 'Launch Lexnip Dev from this worktree before running the focus grant test.' }
    if ($HiddenGrantHost) {
        $report = Join-Path ([System.IO.Path]::GetTempPath()) ("lexnip-hidden-focus-" + [Guid]::NewGuid() + '.txt')
        $errors = "$report.err"
        try {
            $arguments = '-NoProfile -ExecutionPolicy Bypass -File "{0}" -GrantFocusToDev -TimeoutSeconds {1}' -f $PSCommandPath, $TimeoutSeconds
            Write-Host "Hidden focus helper waiting ${TimeoutSeconds}s. Switch to the windowed game and press Guide."
            $child = Start-Process -FilePath powershell.exe -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
                -RedirectStandardOutput $report -RedirectStandardError $errors
            if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report }
            if (Test-Path -LiteralPath $errors) { Get-Content -LiteralPath $errors }
            if ($child.ExitCode -ne 0) { throw "Hidden focus helper exited with code $($child.ExitCode)." }
        }
        finally {
            foreach ($file in $report, $errors) {
                if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
            }
        }
        return
    }
    Add-Type -Path $source -ReferencedAssemblies $assemblies
    [ControllerIsolationProbe]::GrantFocusToDev($dev[0], $TimeoutSeconds)
    return
}
if (-not $WindowedHost) {
    Add-Type -Path $source -ReferencedAssemblies $assemblies
    [ControllerIsolationProbe]::Run($Buttons, $TimeoutSeconds, $NativeFocusWindow.IsPresent, $FocusDelayMs)
    return
}

$exe = Join-Path ([System.IO.Path]::GetTempPath()) ("lexnip-focus-probe-" + [Guid]::NewGuid() + '.exe')
$report = "$exe.txt"
try {
    Add-Type -TypeDefinition ([System.IO.File]::ReadAllText($source)) -ReferencedAssemblies $assemblies `
        -OutputAssembly $exe -OutputType WindowsApplication
    $arguments = '"{0}" "{1}" {2} {3} {4} {5} {6} {7}' -f $report, $Buttons, $TimeoutSeconds, $NativeFocusWindow.IsPresent, $FocusDelayMs, $ConsoleMode, $PID, $WorkerThread.IsPresent
    Write-Host "Windowed probe waiting ${TimeoutSeconds}s. Switch to the windowed game and press $Buttons."
    $child = Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report }
    if ($child.ExitCode -ne 0) { throw "Windowed probe exited with code $($child.ExitCode)." }
}
finally {
    foreach ($file in $report, $exe) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
}
