using System.Runtime.InteropServices;
using static Lexnip.OverlayPrototype.Native;
namespace Lexnip.App;

internal sealed class TrayIcon : IDisposable
{
    internal const uint Callback = 0x8040;
    readonly WindowProc proc;
    readonly Action settings, quit;
    readonly uint taskbarCreated;
    NotifyData data;
    internal nint Hwnd { get; }
    internal bool Added { get; private set; }
    internal TrayIcon(Action settings, Action quit)
    {
        this.settings = settings; this.quit = quit; proc = WndProc;
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        var wc = new WindowClass { Size = (uint)Marshal.SizeOf<WindowClass>(), Proc = proc, Instance = GetModuleHandle(null), ClassName = "LexnipTray" };
        Require(RegisterClassEx(ref wc) != 0, "tray class");
        Hwnd = CreateWindowEx(0, wc.ClassName!, "Lexnip tray", 0, 0, 0, 0, 0, 0, 0, wc.Instance, 0);
        Require(Hwnd != 0, "tray window");
        data = new() { Size = (uint)Marshal.SizeOf<NotifyData>(), Hwnd = Hwnd, Id = 1, Flags = 7, CallbackMessage = Callback, Icon = LoadIcon(0, 32512), Tip = "Lexnip — Settings and Quit", Info = "", InfoTitle = "" };
        Added = ShellNotifyIcon(0, ref data);
        if (!Added) { DestroyWindow(Hwnd); throw new InvalidOperationException("Could not add Lexnip to the system tray."); }
    }
    nint WndProc(nint hwnd, uint msg, nint wp, nint lp)
    {
        if (msg == taskbarCreated) { Added = ShellNotifyIcon(0, ref data); return 0; }
        if (msg == Callback)
        {
            if ((uint)lp == 0x203) settings();
            if ((uint)lp == 0x205)
            {
                var menu = CreatePopupMenu();
                try
                {
                    AppendMenu(menu, 0, 1, "Settings"); AppendMenu(menu, 0, 2, "Quit");
                    GetCursorPos(out var point); SetForegroundWindow(hwnd);
                    var command = TrackPopupMenu(menu, 0x100 | 0x2, point.X, point.Y, 0, hwnd, 0);
                    PostMessage(hwnd, 0, 0, 0);
                    if (command == 1) settings(); else if (command == 2) quit();
                }
                finally { DestroyMenu(menu); }
            }
            return 0;
        }
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    public void Dispose() { if (Added) { ShellNotifyIcon(2, ref data); Added = false; } if (IsWindow(Hwnd)) DestroyWindow(Hwnd); }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct NotifyData
    {
        internal uint Size; internal nint Hwnd; internal uint Id, Flags, CallbackMessage; internal nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Tip;
        internal uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Info;
        internal uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] internal string InfoTitle;
        internal uint InfoFlags; internal Guid Guid; internal nint BalloonIcon;
    }
    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)] static extern bool ShellNotifyIcon(uint message, ref NotifyData data);
    [DllImport("user32.dll", EntryPoint = "LoadIconW")] static extern nint LoadIcon(nint instance, nint name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")] static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(nint menu, uint flags, nuint id, string text);
    [DllImport("user32.dll")] static extern uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hwnd, nint rect);
    [DllImport("user32.dll")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint hwnd);
}
