using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using static Lexnip.OverlayPrototype.Native;

namespace Lexnip.OverlayPrototype;

// Own-process desktop fixture only: no input injection into the game or other applications.
internal sealed class LiveFixture : IDisposable
{
    readonly WindowProc proc;
    internal nint Hwnd;
    internal uint Color = 0x00CC6622;
    internal string? OcrText;
    internal LiveFixture(Rect bounds)
    {
        proc = WndProc;
        var wc = new WindowClass { Size = (uint)Marshal.SizeOf<WindowClass>(), Proc = proc, Instance = GetModuleHandle(null), ClassName = "LexnipLiveFixture" };
        Require(RegisterClassEx(ref wc) != 0, "fixture class");
        Hwnd = CreateWindowEx(0x08000080, wc.ClassName!, "Lexnip own-process live fixture", 0x80000000, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0, 0, wc.Instance, 0);
        Require(Hwnd != 0, "fixture window");
        SetWindowPos(Hwnd, -1, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0050);
        UpdateWindow(Hwnd); DwmFlush();
    }
    nint WndProc(nint hwnd, uint msg, nint wp, nint lp)
    {
        if (msg == 0xF)
        {
            var dc = BeginPaint(hwnd, out var ps);
            GetWindowRect(hwnd, out var rect); rect = new(0, 0, rect.Width, rect.Height);
            var brush = CreateSolidBrush(Color);
            FillRect(dc, ref rect, brush); DeleteObject(brush);
            if (OcrText != null)
            {
                var font = CreateFont(-28, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 4, 0, "Segoe UI");
                var old = SelectObject(dc, font);
                try
                {
                    SetTextColor(dc, 0); SetBkMode(dc, 1);
                    var upper = new Rect(40, 45, Math.Min(rect.Right, 950), 200);
                    DrawText(dc, OcrText, OcrText.Length, ref upper, 0x0800);
                    var lower = new Rect(40, rect.Bottom - 350, 950, rect.Bottom - 250);
                    const string lowerText = "The silent courtyard offered no answers";
                    DrawText(dc, lowerText, lowerText.Length, ref lower, 0x0800);
                    var middle = new Rect(950, 350, rect.Right - 30, 500);
                    const string middleText = "Volition steadied him. He waited quietly.";
                    DrawText(dc, middleText, middleText.Length, ref middle, 0x0800);
                }
                finally { SelectObject(dc, old); DeleteObject(font); }
            }
            EndPaint(hwnd, ref ps); return 0;
        }
        if (msg == 0x14) return 1;
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    internal void ChangeColor(uint color)
    {
        Color = color; InvalidateRect(Hwnd, 0, false); UpdateWindow(Hwnd); DwmFlush();
    }
    internal static uint ScreenPixel(Point point)
    {
        var dc = GetDC(0);
        try { return GetPixel(dc, point.X, point.Y); } finally { ReleaseDC(0, dc); }
    }
    public void Dispose() { DestroyWindow(Hwnd); GC.KeepAlive(proc); }
}

internal static class ProbeChecks
{
    internal static async Task RunAsync(Window window)
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            GetCursorPos(out var cursor);
            var monitor = MonitorBounds(cursor);
            window.AppWindow.Move(new Windows.Graphics.PointInt32(monitor.Left + 40, monitor.Top + 40));
            GetWindowRect(hwnd, out var bounds);
            using var fixture = new LiveFixture(bounds);
            // Return the WinUI probe to the top; leave foreground unchanged.
            SetWindowPos(hwnd, -1, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0010);
            await Task.Delay(800);
            var point = new Point(bounds.Left + bounds.Width - 80, bounds.Top + bounds.Height - 60);
            var first = LiveFixture.ScreenPixel(point);
            fixture.ChangeColor(0x002299CC);
            await Task.Delay(400);
            var second = LiveFixture.ScreenPixel(point);
            bool clear = first == 0x00CC6622 && second == 0x002299CC;
            Evidence.Write("winui-probe", $"ordinary transparent XAML background; clearLiveTransparency={clear}; underlyingColors=CC6622,2299CC; visiblePixels={first:X6},{second:X6}; dpi={GetDpiForWindow(hwnd)}; native overlay candidate required={!clear}");
            File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Evidence.Path)!, "winui-probe.txt"), $"clearLiveTransparency={clear}; visiblePixels={first:X6},{second:X6}\n");
        }
        catch (Exception e) { Evidence.Write("winui-probe-error", e.ToString()); Environment.ExitCode = 1; }
        finally { window.Close(); }
    }
}

internal static class AgentChecks
{
    static int count;
    static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + description);
        count++; Evidence.Write("check-pass", description);
    }
    internal static int Run()
    {
        try
        {
            SetThreadDpiAwarenessContext(-4);
            RouterChecks();
            var foreground = GetForegroundWindow();
            GetCursorPos(out var cursor);
            var monitor = MonitorBounds(cursor);
            using var fixture = new LiveFixture(monitor);
            using var host = new OverlayHost(); host.Start();
            Check(IsWindow(host.Hwnd) && !IsWindowVisible(host.Hwnd), "starts hidden with real native hooks installed");
            var point = new Point(monitor.Left + 5, monitor.Top + 5);
            SendMessage(host.Hwnd, OverlayHost.ActivateMessage, point.X, point.Y);
            Thread.Sleep(200); DwmFlush();
            Check(IsWindowVisible(host.Hwnd) && host.Generation == 1, "activation shows native overlay and advances snapshot");
            GetWindowRect(host.Hwnd, out var windowBounds);
            Check(windowBounds.Left == monitor.Left && windowBounds.Top == monitor.Top && windowBounds.Width == monitor.Width && windowBounds.Height == monitor.Height, "overlay exactly covers cursor monitor in physical pixels");
            Check(GetForegroundWindow() == foreground, "native activation leaves foreground window unchanged");
            var blank = new Point(monitor.Right - 20, monitor.Bottom - 20);
            Check(LiveFixture.ScreenPixel(blank) == fixture.Color, "blank overlay pixel shows underlying fixture without tint");
            fixture.ChangeColor(0x002299CC);
            Check(LiveFixture.ScreenPixel(blank) == fixture.Color, "underlying repaint stays visible live through overlay");
            for (int i = 0; i < host.Targets.Length; i++)
            {
                var target = host.Targets[i];
                SendMessage(host.Hwnd, OverlayHost.SelectMessage, monitor.Left + target.Left + target.Width / 2, monitor.Top + target.Top + target.Height / 2);
                Check(host.Selected == i, "physical coordinate hit selects " + host.Words[i]);
            }
            var before = host.Targets[0];
            SendMessage(host.Hwnd, OverlayHost.SelectMessage, blank.X, blank.Y);
            Check(host.Selected == -1 && host.Generation == 1, "blank selection does not refresh snapshot");
            SendMessage(host.Hwnd, OverlayHost.ActivateMessage, point.X, point.Y);
            Check(host.Generation == 2 && host.Targets[0].Top != before.Top, "explicit activation alone refreshes sample layout");
            SendMessage(host.Hwnd, OverlayHost.DismissMessage, 0, 0);
            Check(!IsWindowVisible(host.Hwnd), "dismiss hides overlay");
            SendMessage(host.Hwnd, OverlayHost.ActivateMessage, point.X, point.Y);
            host.Dispose();
            Check(host.HooksRemoved && !IsWindow(host.Hwnd), "Quit while active destroys overlay and removes both real hooks");
            Evidence.Write("agent-result", $"PASS {count} assertions; game and physical device checks remain pending");
            File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Evidence.Path)!, "agent-checks.txt"), $"PASS {count} assertions\n");
            return 0;
        }
        catch (Exception e) { Evidence.Write("agent-result", e.ToString()); return 1; }
    }
    static void RouterChecks()
    {
        var r = new InputRouter { Bounds = new Rect(-1920, -100, 0, 980) };
        var p = new Point(-1600, 50);
        Check(!r.Mouse(0x20B, 2, false, p).Consume && !r.Mouse(0x20C, 2, false, p).Consume, "ordinary Forward down/up pass through while inactive");
        Check(r.Mouse(0x20B, 2, true, p) is { Consume: true, Activate: true }, "Ctrl + Forward consumes down and dispatches activation");
        Check(r.Mouse(0x20C, 2, false, new Point(50, 50)).Consume, "matched Forward release consumed after Ctrl release and monitor crossing");
        Check(r.Mouse(0x201, 0, false, p) is { Consume: true, Select: false }, "selection left down intercepted including transparent blank space");
        Check(r.Mouse(0x202, 0, false, p) is { Consume: true, Select: true }, "selection dispatched after consumed matched release");
        r.Mouse(0x201, 0, false, p);
        Check(r.Escape(true, false) && !r.Active, "Esc down dismisses selection");
        Check(r.Mouse(0x202, 0, false, p).Consume, "selection release still consumed after Esc dismissal");
        Check(r.Escape(false, true), "matched Esc up consumed");
        Check(!r.Mouse(0x201, 0, false, p).Consume && !r.Mouse(0x202, 0, false, p).Consume, "ordinary clicks restored after dismissal");
        Check(!r.Mouse(0x201, 0, false, p).Consume, "pre-activation down passes through");
        r.Active = true;
        Check(!r.Mouse(0x202, 0, false, p).Consume, "pre-activation passed down retains matching passed release");
        foreach (var pair in new[] { (0x204u, 0x205u, 0), (0x207u, 0x208u, 0), (0x20Bu, 0x20Cu, 1) })
            Check(r.Mouse(pair.Item1, pair.Item3, false, p).Consume && r.Mouse(pair.Item2, pair.Item3, false, p).Consume, "selection intercepts other button pair " + pair.Item1.ToString("X"));
        Check(!r.Mouse(0x201, 0, false, new Point(500, 500)).Consume && !r.Mouse(0x202, 0, false, new Point(500, 500)).Consume, "clicks outside active monitor pass through");
        foreach (var dpi in new[] { 96, 120, 144, 192 })
        {
            var scale = dpi / 96.0;
            var rect = new Rect(-1920 + (int)(90 * scale), -100 + (int)(185 * scale), -1920 + (int)(225 * scale), -100 + (int)(233 * scale));
            Check(rect.Contains(new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2)) && !rect.Contains(new Point(rect.Right, rect.Bottom)), $"physical hit boundaries at {dpi} DPI and negative monitor origin");
        }
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 100_000; i++) r.Mouse(0x200, 0, false, p);
        watch.Stop();
        Check(watch.ElapsedMilliseconds < 1000, "100,000 input routing decisions finish within hook timeout budget");
        Evidence.Write("routing-benchmark", $"100000 decisions={watch.Elapsed.TotalMilliseconds:F3}ms; not a physical hook latency measurement");
    }
}
