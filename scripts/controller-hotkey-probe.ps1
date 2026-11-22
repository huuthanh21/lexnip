param([ValidateSet('Hotkey', 'DeferredKeyUp', 'DesktopShell', 'AttachQueues', 'AttachHelper', 'UnresponsiveSource')][string]$Method = 'Hotkey',
    [string]$App)

$ErrorActionPreference = 'Stop'
if ($App -and $Method -notin 'AttachHelper', 'UnresponsiveSource') { throw 'Use -App with AttachHelper or UnresponsiveSource.' }
if (-not $App -and $Method -eq 'UnresponsiveSource') { throw 'Pass the built app with -App for UnresponsiveSource.' }
$work = Join-Path ([IO.Path]::GetTempPath()) ('lexnip-hotkey-probe-' + [Guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $work
$exe = Join-Path $work 'FocusProbe.exe'
$fixture = $candidate = $null
try {
    Add-Type -Path (Join-Path $PSScriptRoot 'controller-hotkey-probe.cs') `
        -ReferencedAssemblies 'System.Windows.Forms','System.Drawing','System.Core','Microsoft.CSharp' `
        -OutputAssembly $exe -OutputType WindowsApplication
    $arguments = 'candidate "{0}" {1}' -f $work, $Method
    if ($App) { $arguments += ' "{0}"' -f (Resolve-Path -LiteralPath $App).Path }
    $candidate = Start-Process $exe -ArgumentList $arguments -PassThru
    $null = $candidate.Handle
    $fixture = Start-Process $exe -ArgumentList ('fixture "{0}" {1}' -f $work, $Method) -PassThru
    $null = $fixture.Handle
    if (-not $candidate.WaitForExit(12000)) { throw 'The candidate did not finish.' }
    Get-Content -LiteralPath (Join-Path $work 'candidate.txt')
    Get-Content -LiteralPath (Join-Path $work 'fixture.txt')
    if (Select-String -Quiet -Path (Join-Path $work 'fixture.txt') -Pattern 'Fixture received F24|Fixture polled F24 as down') {
        throw 'The foreground app detected the simulated hotkey.'
    }
    if ($candidate.ExitCode -ne 0 -or
        -not (Select-String -Quiet -Path (Join-Path $work 'fixture.txt') -SimpleMatch 'F23 control as raw input')) {
        throw 'The focus experiment did not pass.'
    }
    if ($Method -eq 'UnresponsiveSource') { 'PASS handoff declined without changing focus.' }
    else { "PASS $Method acquired focus after the direct request failed. No F24 reached the fixture." }
}
finally {
    foreach ($process in $candidate, $fixture) {
        if ($process -and -not $process.HasExited) {
            Stop-Process -Id $process.Id
            $null = $process.WaitForExit(2000)
        }
    }
    Remove-Item -LiteralPath $work -Recurse -Force
}
