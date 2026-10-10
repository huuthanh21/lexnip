using System.Diagnostics;
using System.Runtime.InteropServices;
using static Lexnip.OverlayPrototype.Native;

namespace Lexnip.OverlayPrototype;

internal sealed class OverlayHost : IDisposable
{
    internal const uint ActivateMessage = 0x8001, SelectMessage = 0x8002, DismissMessage = 0x8003;
    internal const uint CaptureHideMessage = 0x8004, CaptureRestoreMessage = 0x8005, OcrCompleteMessage = 0x8006;
    readonly MonitorOcr? ocr;
    readonly System.Collections.Concurrent.ConcurrentQueue<(int Generation, OcrSnapshot? Snapshot, string? Error, Point Cursor)> completed = new();
    readonly SemaphoreSlim captureGate = new(1);
    OcrSnapshot? snapshot;
    int captureCount;
    internal int CaptureCount => Volatile.Read(ref captureCount);
    internal OcrSnapshot? Snapshot => snapshot;
    internal Action<string>? DetailsChanged;
    internal nint LauncherHwnd;
    Rect detailsBounds, headerBounds;
    readonly Thread thread;
    readonly ManualResetEventSlim ready = new();
    readonly WindowProc windowProc;
    readonly HookProc mouseProc, keyProc;
    readonly InputRouter router = new();
    internal nint Hwnd { get; private set; }
    internal bool HooksRemoved { get; private set; }
    internal Action? QuitRequested;
    Exception? startupError;
    nint mouseHook, keyHook;
    Rect bounds;
    double scale = 1;
    int generation, selected = -1;
    long hookCount, maxHookTicks;
    string status = "Click a sample word; blank-space clicks are blocked.";
    internal string[] Words = ["volition", "inland", "empire"];
    internal Rect[] Targets = [];
    internal Rect QuitBounds;
    internal int Generation => generation;
    internal int Selected => selected;
    internal Rect Bounds => bounds;

    internal OverlayHost(MonitorOcr? ocr = null)
    {
        this.ocr = ocr;
        windowProc = WndProc; mouseProc = MouseHook; keyProc = KeyHook;
        thread = new Thread(Run) { IsBackground = true, Name = "Lexnip overlay/input" };
        thread.SetApartmentState(ApartmentState.STA);
    }
    internal void Start()
    {
        thread.Start();
        if (!ready.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("Overlay startup timed out");
        if (startupError != null) throw new InvalidOperationException("Overlay startup failed", startupError);
    }
    void Run()
    {
        try
        {
            SetThreadDpiAwarenessContext(-4);
            var instance = GetModuleHandle(null);
            var wc = new WindowClass { Size = (uint)Marshal.SizeOf<WindowClass>(), Proc = windowProc, Instance = instance, ClassName = "LexnipOverlayPrototype" };
            Require(RegisterClassEx(ref wc) != 0, "RegisterClassEx");
            // Alpha-zero / color-key holes are visually clear; hook supplies interception.
            Hwnd = CreateWindowEx(0x08080088, wc.ClassName!, "Lexnip sample selection", 0x80000000, 0, 0, 1, 1, 0, 0, instance, 0);
            Require(Hwnd != 0, "CreateWindowEx");
            Require(SetLayeredWindowAttributes(Hwnd, 0x00FF00FF, 255, 1), "SetLayeredWindowAttributes");
            // Defense in depth; capture also temporarily hides our own visible UI.
            SetWindowDisplayAffinity(Hwnd, 0x11);
            mouseHook = SetWindowsHookEx(14, mouseProc, instance, 0);
            Require(mouseHook != 0, "mouse hook");
            keyHook = SetWindowsHookEx(13, keyProc, instance, 0);
            Require(keyHook != 0, "keyboard hook");
            SetTimer(Hwnd, 1, 5000, 0);
            Evidence.Write("startup", "WinUI 3 shell + native layered overlay; hooks installed; physical coordinates; PerMonitorV2");
            ready.Set();
            int result;
            while ((result = GetMessage(out var msg, 0, 0, 0)) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
            Require(result != -1, "GetMessage");
        }
        catch (Exception e) { startupError = e; Evidence.Write("overlay-error", e.ToString()); ready.Set(); }
        finally
        {
            router.Active = false;
            var mouseOk = mouseHook == 0 || UnhookWindowsHookEx(mouseHook);
            var keyOk = keyHook == 0 || UnhookWindowsHookEx(keyHook);
            HooksRemoved = mouseOk && keyOk;
            if (IsWindow(Hwnd)) DestroyWindow(Hwnd);
            Evidence.Write("cleanup", $"hooksRemoved={HooksRemoved}; windowExists={IsWindow(Hwnd)}");
        }
    }
    nint MouseHook(int code, nint wp, nint lp)
    {
        if (code < 0) return CallNextHookEx(mouseHook, code, wp, lp);
        var start = Stopwatch.GetTimestamp();
        var data = Marshal.PtrToStructure<MouseData>(lp);
        var route = router.Mouse((uint)wp, (int)(data.Data >> 16), (GetAsyncKeyState(0x11) & 0x8000) != 0, data.Point);
        if (route.Activate)
        {
            // One native monitor query; no drawing, logging, capture, OCR or I/O in callback.
            var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(MonitorFromPoint(data.Point, 2), ref monitor)) router.Bounds = monitor.Monitor;
            PostMessage(Hwnd, ActivateMessage, data.Point.X, data.Point.Y);
        }
        else if (route.Select) PostMessage(Hwnd, SelectMessage, data.Point.X, data.Point.Y);
        hookCount++; maxHookTicks = Math.Max(maxHookTicks, Stopwatch.GetTimestamp() - start);
        return route.Consume ? 1 : CallNextHookEx(mouseHook, code, wp, lp);
    }
    nint KeyHook(int code, nint wp, nint lp)
    {
        if (code >= 0 && Marshal.PtrToStructure<KeyData>(lp).Vk == 0x1B)
        {
            var wasActive = router.Active;
            var consume = router.Escape((uint)wp is 0x100 or 0x104, (uint)wp is 0x101 or 0x105);
            if (wasActive && !router.Active) PostMessage(Hwnd, DismissMessage, 0, 0);
            if (consume) return 1;
        }
        return CallNextHookEx(keyHook, code, wp, lp);
    }
    nint WndProc(nint hwnd, uint msg, nint wp, nint lp)
    {
        try
        {
            switch (msg)
            {
                case ActivateMessage: Activate(new((int)wp, (int)lp)); return 0;
                case SelectMessage: Select(new((int)wp, (int)lp)); return 0;
                case DismissMessage: router.Active = false; snapshot = null; ShowWindow(hwnd, 0); Evidence.Write("dismiss", "Esc; selection closed"); return 0;
                case CaptureHideMessage:
                    if (!router.Active || (int)wp != generation) return 0;
                    ShowWindow(hwnd, 0);
                    DwmFlush(); return 1;
                case CaptureRestoreMessage:
                    if (router.Active) ShowWindow(hwnd, 8);
                    return 0;
                case OcrCompleteMessage: ApplyOcr(); return 0;
                case 0x000F: Paint(hwnd); return 0;
                case 0x0014: return 1;
                case 0x0021: return 3; // MA_NOACTIVATE: keep game foreground and live.
                case 0x0113:
                    Evidence.Write("input-stats", $"active={router.Active}; activation={router.Activations}; consumedDown={router.ConsumedDown}; consumedUp={router.ConsumedUp}; passedForward={router.PassedForward}; blankClicks={router.BlankClicks}; callbacks={hookCount}; maxCallbackMs={maxHookTicks * 1000.0 / Stopwatch.Frequency:F3}"); return 0;
                case 0x0010: router.Active = false; KillTimer(hwnd, 1); DestroyWindow(hwnd); return 0;
                case 0x0002: PostQuitMessage(0); return 0;
            }
        }
        catch (Exception e)
        {
            router.Active = false; ShowWindow(hwnd, 0); Evidence.Write("dispatch-error", e.ToString());
        }
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    void Activate(Point point)
    {
        bounds = MonitorBounds(point);
        // Move while hidden/without activating first, then read the actual window DPI.
        Require(SetWindowPos(Hwnd, -1, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0010), "SetWindowPos");
        var dpi = GetDpiForWindow(Hwnd);
        scale = dpi > 0 ? dpi / 96.0 : 1;
        router.Bounds = bounds; router.Active = true;
        generation++; selected = -1;
        snapshot = null;
        // Alternate two layouts so explicit refresh is physically observable without OCR.
        int offset = generation % 2 == 1 ? 100 : 150;
        Targets = Enumerable.Range(0, Words.Length).Select(i => Local(90 + i * 150, offset + 85, 135, 48)).ToArray();
        QuitBounds = Local(420, 24, 135, 42);
        status = "Click a sample word; blank-space clicks are blocked.";
        if (ocr != null)
        {
            Words = []; Targets = [];
            int logicalWidth = (int)(bounds.Width / scale), logicalHeight = (int)(bounds.Height / scale);
            int headerWidth = Math.Max(120, Math.Min(620, logicalWidth - 205));
            int detailsHeight = Math.Max(100, Math.Min(400, logicalHeight - 170));
            headerBounds = Local(24, 24, headerWidth, 110);
            QuitBounds = Local(headerWidth + 40, 24, 135, 42);
            detailsBounds = Local(24, Math.Max(145, logicalHeight - detailsHeight - 25), Math.Min(640, logicalWidth - 48), detailsHeight);
            status = "Capturing cursor monitor once…\nEnglish OCR loading. Game stays live. Esc cancels display.";
            DetailsChanged?.Invoke(status);
        }
        Require(SetWindowPos(Hwnd, -1, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0050), "SetWindowPos");
        InvalidateRect(Hwnd, 0, false);
        Evidence.Write("activation", $"snapshot={generation}; monitor=({bounds.Left},{bounds.Top},{bounds.Width},{bounds.Height}); dpi={dpi}; targets=" + string.Join(";", Targets.Select(r => $"({bounds.Left+r.Left},{bounds.Top+r.Top},{r.Width},{r.Height})")));
        if (ocr != null) _ = CaptureAsync(generation, bounds, point, Stopwatch.StartNew());
    }
    async Task CaptureAsync(int request, Rect monitor, Point cursor, Stopwatch total)
    {
        await captureGate.WaitAsync();
        try
        {
            // Run capture and OCR off the input/message-loop thread. Only the short
            // hide/restore handshake uses that thread; no game input is synthesized.
            await Task.Run(async () =>
            {
                if (SendMessage(Hwnd, CaptureHideMessage, request, 0) == 0) return;
                Windows.Graphics.Imaging.SoftwareBitmap? image = null;
                var capture = Stopwatch.StartNew();
                bool hideLauncher = IsWindowVisible(LauncherHwnd) && !IsIconic(LauncherHwnd);
                try
                {
                    // Async show avoids cross-thread window-message deadlocks if Quit
                    // runs while capture is starting. Never capture visible own UI.
                    if (hideLauncher)
                    {
                        ShowWindowAsync(LauncherHwnd, 0);
                        var hiding = Stopwatch.StartNew();
                        while (IsWindowVisible(LauncherHwnd) && hiding.ElapsedMilliseconds < 500) await Task.Delay(5);
                        if (IsWindowVisible(LauncherHwnd)) throw new InvalidOperationException("Cannot hide launcher for clean capture. Minimize the launcher and activate again.");
                        DwmFlush();
                    }
                    Interlocked.Increment(ref captureCount);
                    image = MonitorOcr.Capture(monitor, ocr!.MaximumDimension);
                }
                finally
                {
                    if (hideLauncher && IsWindow(LauncherHwnd)) ShowWindowAsync(LauncherHwnd, 8);
                    SendMessage(Hwnd, CaptureRestoreMessage, request, 0);
                }
                capture.Stop();
                using (image)
                {
                    var result = await ocr!.RecognizeAsync(image!, monitor, capture.Elapsed.TotalMilliseconds, total);
                    completed.Enqueue((request, result, null, cursor));
                }
                PostMessage(Hwnd, OcrCompleteMessage, 0, 0);
            });
        }
        catch (Exception e)
        {
            completed.Enqueue((request, null, e.Message, cursor));
            PostMessage(Hwnd, OcrCompleteMessage, 0, 0);
            Evidence.Write("ocr-failure", $"snapshot={request}; error={e.Message}");
        }
        finally { captureGate.Release(); }
    }
    void ApplyOcr()
    {
        while (completed.TryDequeue(out var item))
        {
            if (!router.Active || item.Generation != generation) { Evidence.Write("ocr-discard", $"snapshot={item.Generation}; stale or closed"); continue; }
            if (item.Error != null) { status = "OCR failed: " + item.Error + "\nCtrl + Forward retries; Esc returns game control."; }
            else
            {
                snapshot = item.Snapshot!;
                var recognized = snapshot.Words.Where(w => OcrSnapshot.CleanWord(w.Text).Any(char.IsLetter)).ToArray();
                Words = recognized.Select(w => w.Text).ToArray();
                Targets = recognized.Select(w => new Rect(w.Bounds.Left - bounds.Left, w.Bounds.Top - bounds.Top, w.Bounds.Right - bounds.Left, w.Bounds.Bottom - bounds.Top)).ToArray();
                status = $"{Words.Length} words, {snapshot.Lines.Length} lines. Capture {snapshot.CaptureMs:F0} ms; OCR {snapshot.OcrMs:F0} ms; total {snapshot.TotalMs:F0} ms.\nClick an outlined word for captured context. Ctrl + Forward refreshes. No AI.";
                Evidence.Write("ocr-result", $"snapshot={generation}; captureCount={CaptureCount}; monitor=({bounds.Left},{bounds.Top},{bounds.Width},{bounds.Height}); image={snapshot.ImageWidth}x{snapshot.ImageHeight}; words={Words.Length}; lines={snapshot.Lines.Length}; captureMs={snapshot.CaptureMs:F1}; ocrMs={snapshot.OcrMs:F1}; totalMs={snapshot.TotalMs:F1}; targetMet={snapshot.TotalMs <= 1000}; ownUiHiddenDuringCapture=true");
                var hit = Array.FindIndex(recognized, w => w.Bounds.Contains(item.Cursor));
                if (hit >= 0) SetContext(hit);
            }
            DetailsChanged?.Invoke(status); InvalidateRect(Hwnd, 0, false);
        }
    }
    void SetContext(int index)
    {
        selected = index;
        var word = snapshot!.Words.Where(w => OcrSnapshot.CleanWord(w.Text).Any(char.IsLetter)).ElementAt(index);
        var context = snapshot.Context(word);
        status = $"Snapshot {generation} · {context.Word}\nCapture {snapshot.CaptureMs:F0} ms / OCR {snapshot.OcrMs:F0} ms / total {snapshot.TotalMs:F0} ms\n\n{(context.BlockFallback ? "Sentence unclear; captured block:" : "Captured sentence:")}\n{context.Sentence}\n\nNearby captured block:\n{context.Block}";
    }
    Rect Local(int x, int y, int width, int height) => new((int)Math.Round(x * scale), (int)Math.Round(y * scale), (int)Math.Round((x + width) * scale), (int)Math.Round((y + height) * scale));
    void Select(Point screenPoint)
    {
        if (!router.Active) return;
        var point = new Point(screenPoint.X - bounds.Left, screenPoint.Y - bounds.Top);
        if (QuitBounds.Contains(point)) { router.Active = false; ShowWindow(Hwnd, 0); QuitRequested?.Invoke(); return; }
        if (ocr != null && (detailsBounds.Contains(point) || headerBounds.Contains(point))) return;
        selected = Array.FindIndex(Targets, r => r.Contains(point));
        if (selected < 0) { router.BlankClicks++; status = "Blank-space click intercepted. Game received no click."; }
        else if (ocr != null) SetContext(selected);
        else status = $"Selected sample word: {Words[selected]}. No OCR or AI request.";
        Evidence.Write("selection", $"snapshot={generation}; screen=({screenPoint.X},{screenPoint.Y}); targetIndex={selected}");
        DetailsChanged?.Invoke(status);
        InvalidateRect(Hwnd, 0, false);
    }
    void Paint(nint hwnd)
    {
        var dc = BeginPaint(hwnd, out var ps);
        try
        {
            var all = new Rect(0, 0, bounds.Width, bounds.Height);
            Fill(dc, all, 0x00FF00FF);
            var font = CreateFont(-(int)Math.Round(17 * scale), 0, 0, 0, 500, 0, 0, 0, 1, 0, 0, 4, 0, "Segoe UI");
            var old = SelectObject(dc, font);
            try
            {
                SetBkMode(dc, 1); SetTextColor(dc, 0x00FFFFFF);
                if (ocr != null)
                {
                    var pen = CreatePen(0, Math.Max(1, (int)scale), 0x0066DD88);
                    var oldPen = SelectObject(dc, pen); var oldBrush = SelectObject(dc, GetStockObject(5));
                    try
                    {
                        foreach (var r in Targets) Rectangle(dc, r.Left, r.Top, r.Right, r.Bottom);
                        if (selected >= 0) { var r = Targets[selected]; Rectangle(dc, r.Left - 2, r.Top - 2, r.Right + 2, r.Bottom + 2); }
                    }
                    finally { SelectObject(dc, oldPen); SelectObject(dc, oldBrush); DeleteObject(pen); }
                    Box(dc, headerBounds, $"Lexnip OCR — snapshot {generation} · {Words.Length} words\nCtrl + Forward: capture once    Esc: close\nUI hidden briefly during capture; full text also in launcher", 0x00302016);
                    Box(dc, detailsBounds, status, 0x00302016);
                }
                else Box(dc, Local(24, 24, 380, 90), $"Lexnip sample selection — snapshot {generation}\nCtrl + Forward: refresh    Esc: close", 0x00302016);
                Box(dc, QuitBounds, "Quit prototype", 0x00365090);
                if (ocr == null)
                {
                    for (int i = 0; i < Targets.Length; i++) Box(dc, Targets[i], Words[i], i == selected ? 0x00665016u : 0x00403020u);
                    Box(dc, Local(24, 310, 550, 86), status, 0x00302016);
                }
            }
            finally { SelectObject(dc, old); DeleteObject(font); }
        }
        finally { EndPaint(hwnd, ref ps); }
    }
    static void Fill(nint dc, Rect rect, uint color)
    {
        var brush = CreateSolidBrush(color);
        try { FillRect(dc, ref rect, brush); } finally { DeleteObject(brush); }
    }
    static void Box(nint dc, Rect rect, string text, uint color)
    {
        Fill(dc, rect, color); rect.Left += 8; rect.Top += 6;
        DrawText(dc, text, text.Length, ref rect, 0x0010 | 0x0800); // word wrap, no mnemonic interpretation
    }
    public void Dispose()
    {
        if (!thread.IsAlive) return;
        PostMessage(Hwnd, 0x0010, 0, 0);
        if (!thread.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("Overlay hooks did not shut down");
    }
}
