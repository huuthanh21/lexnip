param([Parameter(Mandatory)][string]$Bundle, [Parameter(Mandatory)][string]$Fixture,
    [Parameter(Mandatory)][string]$ReportDirectory)
# The network restriction applies only to a new zero-capability AppContainer.
# Only its temporary bundle copy receives an ACL; registration is not changed.
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
public static class OfflineSandbox {
 [StructLayout(LayoutKind.Sequential)] struct SI { public int cb; public IntPtr reserved,desktop,title; public int x,y,xs,ys,xc,yc,fill,flags; public short show,reserved2; public IntPtr reservedp,input,output,error; }
 [StructLayout(LayoutKind.Sequential)] struct SIX { public SI si; public IntPtr attributes; }
 [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr process,thread; public int pid,tid; }
 [StructLayout(LayoutKind.Sequential)] struct CAPS { public IntPtr sid,capabilities; public int count,reserved; }
 [DllImport("userenv.dll",CharSet=CharSet.Unicode)] static extern int CreateAppContainerProfile(string name,string display,string description,IntPtr caps,int count,out IntPtr sid);
 [DllImport("userenv.dll",CharSet=CharSet.Unicode)] public static extern int DeleteAppContainerProfile(string name);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool ConvertSidToStringSid(IntPtr sid,out IntPtr text);
 [DllImport("advapi32.dll")] static extern IntPtr FreeSid(IntPtr sid);
 [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr value);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr list,int flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr prev,IntPtr returned);
 [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string app,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,int flags,IntPtr environment,string directory,ref SIX startup,out PI process);
 [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr handle,int timeout);
 [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle,out int code);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr handle,int code);
 public static IntPtr Sid;
 public static HashSet<string> Modules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public static string Create(string name) { int hr=CreateAppContainerProfile(name,name,"Temporary Lexnip offline diagnostic",IntPtr.Zero,0,out Sid); if(hr!=0) Marshal.ThrowExceptionForHR(hr); IntPtr text; if(!ConvertSidToStringSid(Sid,out text)) throw new System.ComponentModel.Win32Exception(); try{return Marshal.PtrToStringUni(text);}finally{LocalFree(text);} }
 public static void Free(){if(Sid!=IntPtr.Zero)FreeSid(Sid);Sid=IntPtr.Zero;}
 public static int Run(string exe,string args,string directory){
  IntPtr size=IntPtr.Zero; InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size); var list=Marshal.AllocHGlobal(size); var caps=Marshal.AllocHGlobal(Marshal.SizeOf<CAPS>()); PI pi=new PI();
  try{if(!InitializeProcThreadAttributeList(list,1,0,ref size))throw new System.ComponentModel.Win32Exception(); Marshal.StructureToPtr(new CAPS{sid=Sid},caps,false);
   if(!UpdateProcThreadAttribute(list,0,new IntPtr(0x20009),caps,new IntPtr(Marshal.SizeOf<CAPS>()),IntPtr.Zero,IntPtr.Zero))throw new System.ComponentModel.Win32Exception();
   var start=new SIX{si=new SI{cb=Marshal.SizeOf<SIX>(),flags=1,show=0},attributes=list};
   if(!CreateProcess(exe,new StringBuilder("\""+exe+"\" "+args),IntPtr.Zero,IntPtr.Zero,false,0x80000|0x8000000,IntPtr.Zero,directory,ref start,out pi))throw new System.ComponentModel.Win32Exception();
   Modules.Clear(); var elapsed=Stopwatch.StartNew();
   while(WaitForSingleObject(pi.process,100)!=0){
    try { using(var observed=Process.GetProcessById(pi.pid)) foreach(ProcessModule module in observed.Modules) Modules.Add(module.ModuleName); } catch(InvalidOperationException){} catch(ArgumentException){} catch(System.ComponentModel.Win32Exception){}
    if(elapsed.ElapsedMilliseconds>=60000){TerminateProcess(pi.process,1);WaitForSingleObject(pi.process,5000);throw new Exception("Sandbox process did not finish within 60 seconds.");}
   }
   int code; GetExitCodeProcess(pi.process,out code);return code;
  }finally{if(pi.process!=IntPtr.Zero)CloseHandle(pi.process);if(pi.thread!=IntPtr.Zero)CloseHandle(pi.thread);DeleteProcThreadAttributeList(list);Marshal.FreeHGlobal(list);Marshal.FreeHGlobal(caps);}
 }
}
'@
$profile = 'LexnipOffline-' + [Guid]::NewGuid().ToString('N')
$temporary = Join-Path $env:TEMP $profile
New-Item -ItemType Directory -Path $temporary | Out-Null
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null
try {
    $sid = [OfflineSandbox]::Create($profile)
    Copy-Item -LiteralPath (Join-Path $Bundle 'app') -Destination $temporary -Recurse
    Copy-Item -LiteralPath $Fixture -Destination (Join-Path $temporary 'fixture.png')
    $probeRoot = New-Item -ItemType Directory -Path (Join-Path $temporary 'probe-source')
    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><RuntimeIdentifier>win-x64</RuntimeIdentifier><SelfContained>true</SelfContained></PropertyGroup></Project>' | Set-Content -LiteralPath (Join-Path $probeRoot 'probe.csproj')
    'using System; using System.Net.Sockets; using System.IO; class Program { static int Main(string[] args) { try { using var socket = new TcpClient(); socket.Connect("1.1.1.1",443); File.WriteAllText(args[0],"CONNECTED"); return 1; } catch(SocketException error) { File.WriteAllText(args[0],error.ToString()+"\nNativeErrorCode="+error.NativeErrorCode); return error.NativeErrorCode==10013?0:2; } } }' | Set-Content -LiteralPath (Join-Path $probeRoot 'Program.cs')
    $dotnetExe = & (Join-Path $PSScriptRoot '../../scripts/dotnet.ps1')
    & $dotnetExe publish (Join-Path $probeRoot 'probe.csproj') -c Release -o (Join-Path $temporary 'probe') --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Network probe build failed.' }
    $acl = Get-Acl -LiteralPath $temporary
    $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]::new($sid),'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
    Set-Acl -LiteralPath $temporary -AclObject $acl
    $probeCode = [OfflineSandbox]::Run((Join-Path $temporary 'probe/probe.exe'),('"' + (Join-Path $temporary 'probe.txt') + '"'),$temporary)
    if (Test-Path (Join-Path $temporary 'probe.txt')) { Copy-Item -LiteralPath (Join-Path $temporary 'probe.txt') -Destination $ReportDirectory }
    if ($probeCode -ne 0) { throw "Denied-network probe did not establish WSAEACCES: exit $probeCode" }
    $info = Get-Content -LiteralPath (Join-Path $Bundle 'build-info.json') -Raw | ConvertFrom-Json
    foreach ($engine in @('cpu','auto')) {
        $report = Join-Path $temporary "ocr-$engine.json"
        $code = [OfflineSandbox]::Run((Join-Path $temporary ('app/' + $info.executable)),('--ocr-image "' + (Join-Path $temporary 'fixture.png') + '" "' + $report + '" --engine ' + $engine),$temporary)
        if (Test-Path $report) { Copy-Item -LiteralPath $report -Destination $ReportDirectory }
        @([OfflineSandbox]::Modules | Sort-Object) | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $ReportDirectory "modules-$engine.json")
        if ($code -ne 0) { throw "Network-restricted $engine replay failed: exit $code" }
        if (@((Get-Content -LiteralPath $report -Raw | ConvertFrom-Json).targets).Count -eq 0) {
            throw "Network-restricted $engine replay returned no selectable text."
        }
    }
    $asset = Join-Path $temporary 'app/Assets/Ocr/tiny-rec.onnx'
    Move-Item -LiteralPath $asset -Destination ($asset + '.saved')
    try {
        $report = Join-Path $temporary 'missing-model.json'
        $code = [OfflineSandbox]::Run((Join-Path $temporary ('app/' + $info.executable)),('--ocr-image "' + (Join-Path $temporary 'fixture.png') + '" "' + $report + '" --engine cpu'),$temporary)
        $failure = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
        Copy-Item -LiteralPath $report -Destination $ReportDirectory
        if ($code -ne 1 -or -not $failure.failure -or $failure.targets) { throw 'Missing model did not fail without publishing a snapshot.' }
    } finally { Move-Item -LiteralPath ($asset + '.saved') -Destination $asset }
    $asset = Join-Path $temporary 'app/Assets/Ocr/tiny-det.onnx'
    $original = [IO.File]::ReadAllBytes($asset)
    try {
        [IO.File]::WriteAllBytes($asset, [byte[]]@(0))
        $report = Join-Path $temporary 'corrupt-model.json'
        $code = [OfflineSandbox]::Run((Join-Path $temporary ('app/' + $info.executable)),('--ocr-image "' + (Join-Path $temporary 'fixture.png') + '" "' + $report + '" --engine cpu'),$temporary)
        $failure = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
        Copy-Item -LiteralPath $report -Destination $ReportDirectory
        if ($code -ne 1 -or $failure.failure -notlike '*integrity*tiny-det.onnx*' -or $failure.targets) { throw 'Corrupt CPU model did not fail without publishing a snapshot.' }
    } finally { [IO.File]::WriteAllBytes($asset, $original) }
    Write-Host 'Zero-capability AppContainer denied outbound TCP with WSAEACCES; CPU and production auto OCR completed.'
} finally {
    [OfflineSandbox]::Free()
    [OfflineSandbox]::DeleteAppContainerProfile($profile) | Out-Null
    $resolved = [IO.Path]::GetFullPath($temporary)
    if ([IO.Path]::GetDirectoryName($resolved) -ne [IO.Path]::GetFullPath($env:TEMP).TrimEnd('\') -or [IO.Path]::GetFileName($resolved) -ne $profile) { throw 'Temporary sandbox cleanup escaped its root.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
