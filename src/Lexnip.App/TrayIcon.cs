using System.Runtime.InteropServices;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal sealed class TrayIcon : IDisposable
{
    internal const uint Callback = 0x8040;
    readonly WindowProc proc;
    readonly Action settings;
    readonly Action quit;
    readonly TrayMenu menu;
    readonly uint taskbarCreated;
    NotifyData data;
    readonly nint icon;
    internal nint Hwnd { get; }
    internal bool Added { get; private set; }
    internal bool IsMenuOpen => menu.IsOpen;
    internal void HideMenu() => menu.Hide();
    internal void ShowMenu() { GetCursorPos(out var point); menu.Show(point); }
    internal TrayIcon(Action settings, Action quit, bool excludeFromCapture = true)
    {
        this.settings = settings; this.quit = quit; proc = WndProc;
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        var wc = new WindowClass { Size = (uint)Marshal.SizeOf<WindowClass>(), Proc = proc, Instance = GetModuleHandle(null), ClassName = AppProfile.TrayClass };
        Require(RegisterClassEx(ref wc) != 0, "tray class");
        Hwnd = CreateWindowEx(0, wc.ClassName!, "Lexnip tray", 0, 0, 0, 0, 0, 0, 0, wc.Instance, 0);
        Require(Hwnd != 0, "tray window");
        icon = LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", "Lexnip.ico"), 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x10);
        Require(icon != 0, "tray icon asset");
        data = new() { Size = (uint)Marshal.SizeOf<NotifyData>(), Hwnd = Hwnd, Id = 1, Flags = 7, CallbackMessage = Callback, Icon = icon, Tip = AppProfile.Name + " — Look up words on screen", Info = "", InfoTitle = "" };
        Added = ShellNotifyIcon(0, ref data);
        if (!Added) { DestroyIcon(icon); DestroyWindow(Hwnd); throw new InvalidOperationException("Could not add Lexnip to the system tray."); }
        try { menu = new(settings, quit, excludeFromCapture); }
        catch { ShellNotifyIcon(2, ref data); Added = false; DestroyIcon(icon); DestroyWindow(Hwnd); throw; }
    }
    nint WndProc(nint hwnd, uint msg, nint wp, nint lp)
    {
        if (msg == InstanceControl.ShowSettingsMessage) { settings(); return 0; }
        if (msg == InstanceControl.QuitMessage) { quit(); return 0; }
        if (msg == taskbarCreated) { Added = ShellNotifyIcon(0, ref data); return 0; }
        if (msg == Callback)
        {
            if ((uint)lp == 0x203) settings();
            if ((uint)lp == 0x205)
            {
                ShowMenu();
            }
            return 0;
        }
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    public void Dispose() { menu.Dispose(); if (Added) { ShellNotifyIcon(2, ref data); Added = false; } if (IsWindow(Hwnd)) DestroyWindow(Hwnd); if (icon != 0) DestroyIcon(icon); }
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
    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)] static extern nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string message);
}
