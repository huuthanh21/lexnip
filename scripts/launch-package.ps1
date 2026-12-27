param([switch]$AgentChecks, [switch]$Smoke, [switch]$SettingsSmoke, [switch]$SelectionSmoke,
    [switch]$TrustCertificate, [switch]$NoWait, [switch]$Interactive)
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

function Invoke-HiddenDesktopProcess([string]$ExecutablePath, [string]$Arguments) {
    if (-not ('LexnipHiddenDesktopRunner' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

public static class LexnipHiddenDesktopRunner
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktop(string lpszDesktop, IntPtr lpszDevice, IntPtr pDevmode, int dwFlags, uint dwDesiredAccess, IntPtr lpsa);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool CloseDesktop(IntPtr hDesktop);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string lpApplicationName, string lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes,
        bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory,
        ref STARTUPINFO lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr hObject);

    public static int Run(string exePath, string arguments)
    {
        string desktopName = "LexnipCheck_" + Guid.NewGuid().ToString("N");
        IntPtr hDesktop = CreateDesktop(desktopName, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000u, IntPtr.Zero);
        if (hDesktop == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateDesktop failed");
        try
        {
            var si = new STARTUPINFO
            {
                cb = Marshal.SizeOf(typeof(STARTUPINFO)),
                lpDesktop = desktopName,
                dwFlags = 1,
                wShowWindow = 0
            };
            string cmdLine = "\"" + exePath + "\"" + (string.IsNullOrEmpty(arguments) ? "" : " " + arguments);
            string workDir = Path.GetDirectoryName(exePath);
            PROCESS_INFORMATION pi;
            if (!CreateProcess(exePath, cmdLine, IntPtr.Zero, IntPtr.Zero, false, 0x08000000u, IntPtr.Zero, workDir, ref si, out pi))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateProcess failed");
            try
            {
                WaitForSingleObject(pi.hProcess, 0xFFFFFFFFu);
                uint code;
                if (!GetExitCodeProcess(pi.hProcess, out code))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "GetExitCodeProcess failed");
                return unchecked((int)code);
            }
            finally
            {
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
            }
        }
        finally
        {
            CloseDesktop(hDesktop);
        }
    }
}
'@
    }
    return [LexnipHiddenDesktopRunner]::Run($ExecutablePath, $Arguments)
}

$useHiddenDesktop = (-not $Interactive) -and ($AgentChecks -or $SettingsSmoke)
$arg = if ($AgentChecks) { '--agent-checks' }
    elseif ($Smoke) { '--smoke' }
    elseif ($SettingsSmoke) { '--settings-smoke' }
    elseif ($SelectionSmoke) { '--selection-smoke' }
    else { '' }

if ($useHiddenDesktop) {
    $exitCode = Invoke-HiddenDesktopProcess $exe $arg
} else {
    $startArgs = @{ FilePath = $exe; PassThru = $true; WindowStyle = 'Hidden' }
    if ($arg) { $startArgs.ArgumentList = $arg }
    $process = Start-Process @startArgs
    $null = $process.Handle
    if ($NoWait -and -not $process.WaitForExit(1000)) { return }
    $process.WaitForExit()
    $exitCode = $process.ExitCode
}

if ($exitCode -eq 2) { throw 'Lexnip is busy. Quit this channel through the tray before running diagnostics.' }
if ($exitCode -ne 0) { throw "Lexnip exited with an error. Read $env:USERPROFILE/$(if ($info.channel -eq 'Development') { '.lexnip-dev' } else { '.lexnip' })/logs/lexnip-diagnostics.log." }

if ($AgentChecks) {
    if ($useHiddenDesktop) {
        $activationExit = Invoke-HiddenDesktopProcess $exe '--activation-checks'
    } else {
        $activationProcess = Start-Process -FilePath $exe -ArgumentList '--activation-checks' -PassThru -WindowStyle Hidden
        $null = $activationProcess.Handle
        $activationProcess.WaitForExit()
        $activationExit = $activationProcess.ExitCode
    }
    if ($activationExit -ne 0) { throw 'Activation checks failed. Read app/activation-checks.txt in this bundle.' }
}
