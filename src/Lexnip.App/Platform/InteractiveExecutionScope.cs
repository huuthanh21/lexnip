using System.Runtime.InteropServices;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

// Hidden tray windows make Windows treat foreground OCR as background work.
// Set process QoS so native worker pools benefit too; restore it when OCR ends.
internal sealed class InteractiveExecutionScope : IDisposable
{
    static readonly object sync = new();
    static readonly uint stateSize = (uint)Marshal.SizeOf<PowerThrottlingState>();
    static int users;
    static PowerThrottlingState original;
    static bool applied;
    bool disposed;

    internal InteractiveExecutionScope()
    {
        lock (sync)
        {
            if (users++ != 0) return;
            original = new() { Version = 1 };
            if (!GetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref original, stateSize))
            {
                AppEvidence.Write("ocr-execution-policy", $"readFailed={Marshal.GetLastWin32Error()}");
                return;
            }
            var active = original;
            active.ControlMask |= ExecutionSpeedThrottling;
            active.StateMask &= ~ExecutionSpeedThrottling;
            applied = SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref active, stateSize);
            if (!applied) AppEvidence.Write("ocr-execution-policy", $"applyFailed={Marshal.GetLastWin32Error()}");
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
            if (--users != 0 || !applied) return;
            applied = false;
            if (!SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref original, stateSize))
                AppEvidence.Write("ocr-execution-policy", $"restoreFailed={Marshal.GetLastWin32Error()}");
        }
    }
}
