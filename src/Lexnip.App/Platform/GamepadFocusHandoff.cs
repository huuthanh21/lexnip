using System.ComponentModel;
using System.Diagnostics;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

internal static class GamepadFocusHandoff
{
    internal const string Command = "--gamepad-focus-handoff";

    internal static Process? Start(nint source, nint target)
    {
        if (Environment.ProcessPath is not { } executable || GetForegroundWindow() != source) return null;
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(Command);
        start.ArgumentList.Add(source.ToString());
        start.ArgumentList.Add(target.ToString());
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        try { return Process.Start(start); }
        catch (Win32Exception error)
        {
            AppEvidence.Write("gamepad-focus", $"handoffStartError={error.NativeErrorCode}");
            return null;
        }
    }

    internal static int Run(string[] args)
    {
        if (args.Length != 4 || !nint.TryParse(args[1], out var source) || !nint.TryParse(args[2], out var target) ||
            !uint.TryParse(args[3], out var owner) || source == 0 || target == 0 || owner == 0)
            return 2;

        var foregroundThread = GetWindowThreadProcessId(source, out _);
        if (foregroundThread == 0 || !StillCurrent()) return 2;
        // Joining input queues can block on an unresponsive game. The main app can
        // terminate this process, and the watchdog also covers an unexpected app exit.
        using var watchdog = new Timer(static _ =>
        {
            using var self = Process.GetCurrentProcess();
            self.Kill();
        }, null, 750, Timeout.Infinite);
        const uint abortIfUnresponsive = 0x23; // BLOCK | ABORTIFHUNG | ERRORONEXIT
        if (SendMessageTimeout(source, 0, 0, 0, abortIfUnresponsive, 75, out _) == 0 || !StillCurrent()) return 3;

        if (!GetWindowRect(target, out var bounds)) return 4;
        var relay = CreateWindowEx(0x80, "Static", "Lexnip", 0x80000000, bounds.Left, bounds.Top, 1, 1,
            0, 0, GetModuleHandle(null), 0);
        if (relay == 0) return 4;
        try
        {
            ShowWindow(relay, 8);
            var thread = GetCurrentThreadId();
            if (!StillCurrent()) return 5;
            if (!AttachThreadInput(thread, foregroundThread, true)) return 6;
            try
            {
                if (!StillCurrent()) return 5;
                // Activate a window on the joined queue, then leave the queue before
                // giving Lexnip's separate focus window the foreground.
                if (!SetWindowPos(relay, 0, 0, 0, 0, 0, 3) || GetForegroundWindow() != relay) return 7;
            }
            finally { AttachThreadInput(thread, foregroundThread, false); }

            return GetForegroundWindow() == relay && IsTargetCurrent() && SetForegroundWindow(target) ? 0 : 8;
        }
        finally { DestroyWindow(relay); }

        bool StillCurrent() => GetForegroundWindow() == source &&
            GetWindowThreadProcessId(source, out _) == foregroundThread && IsTargetCurrent();
        bool IsTargetCurrent() => GetWindowThreadProcessId(target, out var process) != 0 && process == owner;
    }
}
