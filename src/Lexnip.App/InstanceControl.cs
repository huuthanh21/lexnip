using System.Runtime.InteropServices;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static class InstanceControl
{
    internal const uint ShowSettingsMessage = 0x8041, QuitMessage = 0x8042;

    internal static bool Send(uint message)
    {
        // A second launch can arrive before the first has finished creating its tray.
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var hwnd = FindWindow(AppProfile.TrayClass, null);
            if (hwnd != 0)
            {
                GetWindowThreadProcessId(hwnd, out var processId);
                AllowSetForegroundWindow(processId);
                // The tray Settings callback also works with the accepted V1 build during migration.
                return message == ShowSettingsMessage
                    ? PostMessage(hwnd, TrayIcon.Callback, 1, 0x203)
                    : PostMessage(hwnd, message, 0, 0);
            }
            Thread.Sleep(50);
        }
        return false;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string className, string? title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint processId);
}
