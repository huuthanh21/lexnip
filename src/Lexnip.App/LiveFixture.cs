using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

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
        // Diagnostic processes are launched with STARTUPINFO's hidden state. The first
        // ShowWindow can inherit it; the next explicitly presents this owned fixture.
        ShowWindow(Hwnd, 8); ShowWindow(Hwnd, 8);
        SetWindowPos(Hwnd, -1, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0050);
        UpdateWindow(Hwnd); Require(GdiFlush(), "fixture paint flush"); DwmFlush();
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
        Color = color; InvalidateRect(Hwnd, 0, false); UpdateWindow(Hwnd);
        // Capture runs on a different thread: publish this thread's queued GDI drawing first.
        Require(GdiFlush(), "fixture paint flush"); DwmFlush();
    }
    internal static uint ScreenPixel(Point point)
    {
        var dc = GetDC(0);
        try { return GetPixel(dc, point.X, point.Y); } finally { ReleaseDC(0, dc); }
    }
    public void Dispose() { DestroyWindow(Hwnd); GC.KeepAlive(proc); }
}

