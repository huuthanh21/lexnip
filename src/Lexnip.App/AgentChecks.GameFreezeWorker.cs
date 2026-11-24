using System.Diagnostics;
using System.Runtime.InteropServices;
using Lexnip.App.Platform;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    internal const string GameFreezeFixtureCommand = "--game-freeze-fixture";
    internal const string GameFreezeOwnerCommand = "--game-freeze-test-owner";

    internal static void RunGameFreezeWorkerChecks()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Lexnip-freeze-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        Process? fixture = null;
        Process? owner = null;
        GameFreeze? lease = null;
        var token = Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(token, "ready"));
        using var start = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(token, "start"));
        using var heartbeat = new EventWaitHandle(false, EventResetMode.AutoReset, EventName(token, "pulse"));
        using var stop = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(token, "stop"));
        using var ownerReady = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(token, "owner"));
        try
        {
            // The fixture has its own image name. Production correctly refuses to suspend Lexnip itself.
            // Hard links give the copied app host its runtime files without changing the build output.
            foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory))
            {
                var destination = Path.Combine(directory, Path.GetFileName(file));
                if (!CreateHardLink(destination, file, 0)) File.Copy(file, destination);
            }
            var executable = Path.Combine(directory, "FreezeFixture.exe");
            File.Copy(Environment.ProcessPath!, executable);
            fixture = StartFreezeCheckProcess(executable, GameFreezeFixtureCommand, token, directory);
            AllowSetForegroundWindow((uint)fixture.Id);
            start.Set();
            Check(ready.WaitOne(10000), "freeze fixture started");
            var window = nint.Parse(File.ReadAllText(Path.Combine(directory, "window")));
            Check(GetForegroundWindowForFreezeCheck() == window, "freeze fixture owns foreground");
            Check(heartbeat.WaitOne(2000), "freeze fixture heartbeat before suspension");

            lease = GameFreeze.TryStart(window, window);
            Check(lease is not null, "freeze worker launched");
            Check(SpinWait.SpinUntil(() => lease!.IsSettled, 5000) && !lease!.IsReleased, "freeze worker acknowledged suspension");
            while (heartbeat.WaitOne(0)) { }
            Check(!heartbeat.WaitOne(350), "fixture stops while suspended");
            lease!.Dispose();
            Check(SpinWait.SpinUntil(() => lease.IsReleased, 5000), "freeze worker exited after release");
            Check(heartbeat.WaitOne(3000), "fixture resumes after release");
            lease = null;

            owner = StartFreezeCheckProcess(Environment.ProcessPath!, GameFreezeOwnerCommand, token, window.ToString());
            Check(ownerReady.WaitOne(7000), "independent owner acknowledged suspension");
            while (heartbeat.WaitOne(0)) { }
            Check(!heartbeat.WaitOne(350), "fixture stops before owner death");
            owner.Kill();
            Check(owner.WaitForExit(5000), "test owner exited");
            Check(heartbeat.WaitOne(5000), "fixture resumes after owner death");
        }
        finally
        {
            lease?.Dispose();
            if (owner is not null)
            {
                if (!owner.HasExited) { owner.Kill(); owner.WaitForExit(5000); }
                owner.Dispose();
            }
            stop.Set();
            if (fixture is not null)
            {
                if (!fixture.WaitForExit(5000)) { fixture.Kill(); fixture.WaitForExit(5000); }
                fixture.Dispose();
            }
            try { Directory.Delete(directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static Process StartFreezeCheckProcess(string executable, params string[] args)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return Process.Start(start) ?? throw new InvalidOperationException("Could not start freeze check process.");
    }

    internal static int RunGameFreezeFixture(string[] args)
    {
        if (args.Length != 3 || !Guid.TryParseExact(args[1], "N", out _)) return 2;
        using var start = EventWaitHandle.OpenExisting(EventName(args[1], "start"));
        using var ready = EventWaitHandle.OpenExisting(EventName(args[1], "ready"));
        using var pulse = EventWaitHandle.OpenExisting(EventName(args[1], "pulse"));
        using var stop = EventWaitHandle.OpenExisting(EventName(args[1], "stop"));
        if (!start.WaitOne(10000)) return 3;
        var window = CreateWindowExForFreezeCheck(0, "Static", "Lexnip freeze fixture", 0x00CF0000,
            100, 100, 300, 200, 0, 0, 0, 0);
        if (window == 0) return 4;
        try
        {
            ShowWindowForFreezeCheck(window, 5);
            if (!SetForegroundWindowForFreezeCheck(window)) return 5;
            File.WriteAllText(Path.Combine(args[2], "window"), window.ToString());
            ready.Set();
            var deadline = Environment.TickCount64 + 35000;
            while (Environment.TickCount64 < deadline && !stop.WaitOne(25)) pulse.Set();
            return 0;
        }
        finally { DestroyWindowForFreezeCheck(window); }
    }

    internal static int RunGameFreezeTestOwner(string[] args)
    {
        if (args.Length != 3 || !Guid.TryParseExact(args[1], "N", out _) || !nint.TryParse(args[2], out var window)) return 2;
        using var ready = EventWaitHandle.OpenExisting(EventName(args[1], "owner"));
        using var lease = GameFreeze.TryStart(window, window);
        if (lease is null || !SpinWait.SpinUntil(() => lease.IsSettled, 5000) || lease.IsReleased) return 3;
        ready.Set();
        Thread.Sleep(TimeSpan.FromSeconds(10));
        return 0;
    }

    private static string EventName(string token, string suffix) => @"Local\LexnipFreezeCheck-" + token + "-" + suffix;
    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string newName, string existingName, nint securityAttributes);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint processId);
    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExForFreezeCheck(uint exStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll", EntryPoint = "ShowWindow")] private static extern bool ShowWindowForFreezeCheck(nint window, int command);
    [DllImport("user32.dll", EntryPoint = "SetForegroundWindow")] private static extern bool SetForegroundWindowForFreezeCheck(nint window);
    [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")] private static extern nint GetForegroundWindowForFreezeCheck();
    [DllImport("user32.dll", EntryPoint = "DestroyWindow")] private static extern bool DestroyWindowForFreezeCheck(nint window);
}
