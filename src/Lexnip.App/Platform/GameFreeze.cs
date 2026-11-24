using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Lexnip.App.Platform;

internal interface IGameFreeze : IDisposable
{
    bool IsSettled { get; }
    bool IsReleased { get; }
}

internal sealed class GameFreeze : IGameFreeze
{
    internal const string Command = "--game-freeze-worker";
    private const uint Query = 0x1000, SuspendResume = 0x0800, Synchronize = 0x00100000;
    private const int StartupMilliseconds = 2000;
    private readonly object gate = new();
    private readonly EventWaitHandle release;
    private readonly EventWaitHandle acknowledged;
    private bool released;
    private bool disposed;

    private GameFreeze(EventWaitHandle release, EventWaitHandle acknowledged)
    {
        this.release = release;
        this.acknowledged = acknowledged;
    }

    // Settled means suspension was acknowledged, or the worker exited without suspending.
    public bool IsSettled { get { lock (gate) return released || acknowledged.WaitOne(0); } }
    public bool IsReleased { get { lock (gate) return released; } }

    internal static GameFreeze? TryStart(nint sourceWindow, nint expectedForegroundWindow)
    {
        if (sourceWindow == 0 || expectedForegroundWindow == 0 || Environment.ProcessPath is not { } executable ||
            GetWindowThreadProcessId(sourceWindow, out var pid) == 0 || pid == (uint)Environment.ProcessId ||
            GetForegroundWindow() != expectedForegroundWindow) return null;

        using var target = OpenProcess(Query, false, pid);
        using var owner = OpenProcess(Query, false, (uint)Environment.ProcessId);
        if (target.IsInvalid || owner.IsInvalid || !Identity(target, pid, out var creation) ||
            !GetProcessTimes(owner, out var ownerCreated, out _, out _, out _)) return null;
        var ownerCreation = ((long)ownerCreated.High << 32) | ownerCreated.Low;
        var token = Guid.NewGuid().ToString("N");
        EventWaitHandle? release = null, acknowledged = null;
        try
        {
            release = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\LexnipFreezeRelease-" + token);
            acknowledged = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\LexnipFreezeAck-" + token);
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in new[] { Command, token, sourceWindow.ToString(), expectedForegroundWindow.ToString(),
                pid.ToString(CultureInfo.InvariantCulture), creation.ToString(CultureInfo.InvariantCulture),
                Environment.ProcessId.ToString(CultureInfo.InvariantCulture), ownerCreation.ToString(CultureInfo.InvariantCulture),
                (Environment.TickCount64 + StartupMilliseconds).ToString(CultureInfo.InvariantCulture) })
                start.ArgumentList.Add(arg);
            var worker = Process.Start(start);
            if (worker is null) return null;
            var freeze = new GameFreeze(release, acknowledged);
            release = null;
            acknowledged = null;
            _ = freeze.ObserveExitAsync(worker);
            return freeze;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
        finally { release?.Dispose(); acknowledged?.Dispose(); }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            if (!released) release.Set();
        }
    }

    private async Task ObserveExitAsync(Process worker)
    {
        try { await worker.WaitForExitAsync().ConfigureAwait(false); }
        catch (Exception error) when (error is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Dispose();
        }
        finally
        {
            worker.Dispose();
            lock (gate)
            {
                released = true;
                release.Dispose();
                acknowledged.Dispose();
            }
        }
    }

    internal static int Run(string[] args)
    {
        if (args.Length != 9 || !Guid.TryParseExact(args[1], "N", out _) ||
            !nint.TryParse(args[2], out var source) || !nint.TryParse(args[3], out var foreground) ||
            !uint.TryParse(args[4], out var pid) || !long.TryParse(args[5], out var creation) ||
            !uint.TryParse(args[6], out var ownerId) || !long.TryParse(args[7], out var ownerCreation) ||
            !long.TryParse(args[8], out var deadline) ||
            source == 0 || foreground == 0 || pid == 0 || ownerId == 0 || pid == ownerId || pid == (uint)Environment.ProcessId)
            return 2;
        try
        {
            using var release = EventWaitHandle.OpenExisting(@"Local\LexnipFreezeRelease-" + args[1]);
            using var acknowledged = EventWaitHandle.OpenExisting(@"Local\LexnipFreezeAck-" + args[1]);
            using var owner = OpenProcess(Synchronize | Query, false, ownerId);
            using var target = OpenProcess(SuspendResume | Query | Synchronize, false, pid);
            if (owner.IsInvalid || target.IsInvalid || !GetProcessTimes(owner, out var ownerCreated, out _, out _, out _) ||
                (((long)ownerCreated.High << 32) | ownerCreated.Low) != ownerCreation ||
                !Identity(target, pid, out var actual) || actual != creation ||
                !ProcessIdToSessionId(ownerId, out var ownerSession) || !ProcessIdToSessionId(pid, out var targetSession) || ownerSession != targetSession)
                return 3;
            bool ForegroundMatches() => GetForegroundWindow() == foreground &&
                (foreground == source || (GetWindowThreadProcessId(foreground, out var foregroundPid) != 0 && foregroundPid == ownerId));
            bool SourceMatches() => GetWindowThreadProcessId(source, out var current) != 0 && current == pid;
            if (Environment.TickCount64 > deadline || release.WaitOne(0) ||
                WaitForSingleObject(owner, 0) != 0x102 || WaitForSingleObject(target, 0) != 0x102 ||
                !ForegroundMatches() || !SourceMatches()) return 4;
            if (NtSuspendProcess(target) < 0) return 5;
            var status = 0;
            try
            {
                acknowledged.Set();
                var handles = new[] { release.SafeWaitHandle.DangerousGetHandle(), owner.DangerousGetHandle() };
                while (ForegroundMatches() && SourceMatches())
                {
                    var wait = WaitForMultipleObjects(2, handles, false, 100);
                    if (wait == 0 || wait == 1) break;
                    if (wait != 0x102) { status = 8; break; }
                }
            }
            finally
            {
                var resumeStatus = NtResumeProcess(target);
                for (var attempt = 0; resumeStatus < 0 && attempt < 2; attempt++)
                {
                    Thread.Sleep(50);
                    resumeStatus = NtResumeProcess(target);
                }
                if (resumeStatus < 0)
                {
                    status = 7;
                    AppEvidence.Write("game-freeze", $"resumeStatus=0x{resumeStatus:X8}");
                }
            }
            return status;
        }
        catch (Exception error) when (error is WaitHandleCannotBeOpenedException or UnauthorizedAccessException or IOException or System.ComponentModel.Win32Exception)
        {
            return 6;
        }
    }

    private static bool Identity(SafeProcessHandle process, uint pid, out long creation)
    {
        creation = 0;
        if (!ProcessIdToSessionId(pid, out var session) || !ProcessIdToSessionId((uint)Environment.ProcessId, out var ownSession) || session != ownSession ||
            !GetProcessTimes(process, out var created, out _, out _, out _)) return false;
        creation = ((long)created.High << 32) | created.Low;
        var path = new StringBuilder(32768);
        var size = path.Capacity;
        if (!QueryFullProcessImageName(process, 0, path, ref size)) return false;
        var image = path.ToString();
        var name = Path.GetFileName(image);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        return !image.StartsWith(windows, StringComparison.OrdinalIgnoreCase) &&
            !name.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) &&
            !name.Equals("Lexnip.exe", StringComparison.OrdinalIgnoreCase) &&
            !name.Equals("Lexnip.Dev.exe", StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)] private struct FileTime { internal uint Low, High; }
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool ProcessIdToSessionId(uint pid, out uint session);
    [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(SafeProcessHandle process, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder path, ref int size);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);
    [DllImport("kernel32.dll")] private static extern uint WaitForMultipleObjects(uint count, nint[] handles, bool waitAll, uint milliseconds);
    [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(SafeProcessHandle process);
    [DllImport("ntdll.dll")] private static extern int NtResumeProcess(SafeProcessHandle process);
}
