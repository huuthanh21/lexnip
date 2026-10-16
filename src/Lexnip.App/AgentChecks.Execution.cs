using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static void RunExecutionPolicyChecks()
    {
        PowerThrottlingState Read()
        {
            var state = new PowerThrottlingState { Version = 1 };
            Require(GetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, 12), "read test power policy");
            return state;
        }
        void Write(PowerThrottlingState state) =>
            Require(SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, 12), "set test power policy");
        var original = Read();
        var background = original;
        uint timerPolicy = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? 4u : 0u;
        background.ControlMask |= ExecutionSpeedThrottling | timerPolicy;
        background.StateMask |= ExecutionSpeedThrottling | timerPolicy;
        try
        {
            Write(background);
            using (var first = new InteractiveExecutionScope())
            {
                using var second = new InteractiveExecutionScope();
                var active = Read();
                Check((active.ControlMask & ExecutionSpeedThrottling) != 0 &&
                    (active.StateMask & ExecutionSpeedThrottling) == 0 &&
                    (active.ControlMask & ~ExecutionSpeedThrottling) == (background.ControlMask & ~ExecutionSpeedThrottling) &&
                    (active.StateMask & ~ExecutionSpeedThrottling) == (background.StateMask & ~ExecutionSpeedThrottling),
                    "interactive OCR overrides background execution without changing the timer-resolution policy");
                first.Dispose();
                active = Read();
                Check((active.ControlMask & ExecutionSpeedThrottling) != 0 && (active.StateMask & ExecutionSpeedThrottling) == 0,
                    "overlapping OCR keeps interactive execution until the final operation ends");
            }
            var restored = Read();
            Check(restored.ControlMask == background.ControlMask && restored.StateMask == background.StateMask,
                "the final OCR operation restores the exact original power policy");
            try
            {
                using var canceled = new InteractiveExecutionScope();
                throw new OperationCanceledException();
            }
            catch (OperationCanceledException) { }
            restored = Read();
            Check(restored.ControlMask == background.ControlMask && restored.StateMask == background.StateMask,
                "an interrupted OCR scope restores background execution");
        }
        finally { Write(original); }
    }
}
