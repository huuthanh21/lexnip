using System.Runtime.InteropServices;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal sealed partial class DefinitionOverlay : IDisposable
{
    internal const uint ActivateMessage = 0x8001, ClickMessage = 0x8002, DismissMessage = 0x8003;
    internal const uint StateMessage = 0x8004;
    const uint HideMessage = 0x8005, RestoreMessage = 0x8006, InvokeMessage = 0x8007;
    readonly LookupController controller;
    readonly Thread thread;
    readonly ManualResetEventSlim ready = new();
    readonly WindowProc proc;
    readonly HookProc mouse, keyboard;
    readonly AppInputRouter router = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<LookupState> updates = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<Action> commands = new();
    nint mouseHook, keyHook;
    nint sourceWindow;
    internal nint Hwnd { get; private set; }
    internal bool HooksRemoved { get; private set; }
    internal LookupState ViewState = new(0, LookupMode.Closed);
    internal Rect Monitor, Panel, RetryBounds;
    internal Rect CloseBounds;
    internal Rect ContextBounds;
    internal bool ContextExpanded;
    double contextReveal = 1;
    long contextAnimationStart;
    const nuint ContextTimer = 41;
    // Native rendering checks sample the presented frame while its replacement is being drawn.
    internal Action<nint>? BackgroundPainted;
    internal Action? FrameRevealed;
    OverlayPalette palette = null!;
    nint backDc, backBitmap, backOriginal;
    int backWidth, backHeight;
    OverlayTextRenderer textRenderer = null!;
    Point hover = new(-1, -1);
    internal Point Cursor;
    internal double Scale = 1;
    internal Rect ContentUpBounds, ContentDownBounds, TranslationUpBounds, TranslationDownBounds;
    internal int ContentOffset, TranslationOffset, ContentOverflow, TranslationOverflow;
    long scrollGeneration;
    bool captureHidden;
    bool installInputHooks = true;
    Exception? startupFailure;
    internal DefinitionOverlay(LookupController controller)
    {
        this.controller = controller; proc = WndProc; mouse = MouseHook; keyboard = KeyHook;
        thread = new(Run) { IsBackground = true, Name = "Lexnip native overlay/input" };
        thread.SetApartmentState(ApartmentState.STA);
        controller.Changed += StateChanged;
        InitializeSelection(); InitializeTranslation();
    }
    internal void Start(bool installHooks = true)
    {
        installInputHooks = installHooks;
        thread.Start();
        if (!ready.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("Overlay startup timed out.");
        if (startupFailure is not null) throw new InvalidOperationException("Overlay startup failed.", startupFailure);
    }
    internal void SetShortcut(ActivationShortcut shortcut) => router.Shortcut = shortcut;
    internal void InvokeOnThread(Action action)
    {
        if (Environment.CurrentManagedThreadId == thread.ManagedThreadId) { action(); return; }
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        commands.Enqueue(() =>
        {
            try { action(); completion.TrySetResult(); }
            catch (Exception error) { completion.TrySetException(error); }
        });
        Require(PostMessage(Hwnd, InvokeMessage, 0, 0), "overlay dispatch");
        completion.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
    }
    void StateChanged(LookupState value) { updates.Enqueue(value); PostMessage(Hwnd, StateMessage, 0, 0); }
    void Run()
    {
        try
        {
            SetThreadDpiAwarenessContext(-4);
            var instance = GetModuleHandle(null);
            var wc = new WindowClass { Size = (uint)Marshal.SizeOf<WindowClass>(), Proc = proc, Instance = instance, ClassName = "LexnipDefinitionOverlay" };
            Require(RegisterClassEx(ref wc) != 0, "overlay registration");
            Hwnd = CreateWindowEx(0x08080088, wc.ClassName!, "Lexnip", 0x80000000, 0, 0, 1, 1, 0, 0, instance, 0);
            Require(Hwnd != 0, "overlay window");
            Require(SetLayeredWindowAttributes(Hwnd, 0x00FF00FF, 255, 1), "layered transparency");
            if (installInputHooks)
            {
                mouseHook = SetWindowsHookEx(14, mouse, instance, 0); Require(mouseHook != 0, "mouse hook");
                keyHook = SetWindowsHookEx(13, keyboard, instance, 0); Require(keyHook != 0, "keyboard hook");
            }
            palette = OverlayPalette.SystemTheme();
            textRenderer = new();
            ready.Set();
            while (GetMessage(out var msg, 0, 0, 0) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
        }
        catch (Exception error) { startupFailure = error; ready.Set(); AppEvidence.Write("overlay-failure", error.GetType().Name); }
        finally
        {
            router.Active = false;
            var mouseRemoved = mouseHook == 0 || UnhookWindowsHookEx(mouseHook);
            var keyRemoved = keyHook == 0 || UnhookWindowsHookEx(keyHook);
            HooksRemoved = mouseRemoved && keyRemoved;
            if (IsWindow(Hwnd)) DestroyWindow(Hwnd);
            ResetSelectionBackdrop(); ReleaseBackBuffer(); textRenderer?.Dispose();
            updates.Clear(); ViewState = new(0, LookupMode.Closed);
            AppEvidence.Write("overlay-cleanup", $"hooksRemoved={HooksRemoved}; windowExists={IsWindow(Hwnd)}");
        }
    }
    internal nint MouseHook(int code, nint wp, nint lp)
    {
        if (code < 0) return CallNextHookEx(mouseHook, code, wp, lp);
        var data = Marshal.PtrToStructure<MouseData>(lp);
        bool inputAvailable = OwnsInput(data.Point);
        if ((uint)wp == 0x0200 && router.Active && inputAvailable)
            PostMessage(Hwnd, 0x0200, 0, (nint)(((data.Point.Y - Monitor.Top) << 16) | ((data.Point.X - Monitor.Left) & 0xffff)));
        if ((uint)wp == 0x020A && router.Active && inputAvailable && Panel.Contains(new(data.Point.X - Monitor.Left, data.Point.Y - Monitor.Top)))
        {
            PostMessage(Hwnd, 0x020A, (nint)data.Data, (nint)((data.Point.Y << 16) | (data.Point.X & 0xffff)));
            return 1;
        }
        bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
        var route = router.Mouse((uint)wp, (int)(data.Data >> 16), Down(0x11), Down(0x12), Down(0x10), Down(0x5B) || Down(0x5C), data.Point, inputAvailable);
        if (route.Activate)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(MonitorFromPoint(data.Point, 2), ref info)) router.Bounds = info.Monitor;
            PostMessage(Hwnd, ActivateMessage, data.Point.X, data.Point.Y);
        }
        else if (route.Click) PostMessage(Hwnd, ClickMessage, data.Point.X, data.Point.Y);
        return route.Consume ? 1 : CallNextHookEx(mouseHook, code, wp, lp);
    }
    internal nint KeyHook(int code, nint wp, nint lp)
    {
        if (code >= 0 && Marshal.PtrToStructure<KeyData>(lp).Vk == 0x1B)
        {
            bool active = router.Active;
            bool inputAvailable = !GetCursorPos(out var cursor) || OwnsInput(cursor);
            bool consume = router.Escape((uint)wp is 0x100 or 0x104, (uint)wp is 0x101 or 0x105, inputAvailable);
            if (active && !router.Active) PostMessage(Hwnd, DismissMessage, 0, 0);
            if (consume) return 1;
        }
        return CallNextHookEx(keyHook, code, wp, lp);
    }
    bool OwnsInput(Point point)
    {
        if (!router.Active) return true;
        var target = GetAncestor(WindowFromPoint(point), 2); // GA_ROOT
        return target == Hwnd || (sourceWindow != 0 && target == sourceWindow);
    }
    nint WndProc(nint hwnd, uint msg, nint wp, nint lp)
    {
        try
        {
            switch (msg)
            {
                case ActivateMessage:
                    // Retire the old frame before moving or starting the fresh capture.
                    ShowWindow(hwnd, 0);
                    Cursor = new((int)wp, (int)lp); Monitor = MonitorBounds(Cursor); router.Bounds = Monitor; router.Active = true;
                    sourceWindow = GetAncestor(WindowFromPoint(Cursor), 2);
                    hover = new(Cursor.X - Monitor.Left, Cursor.Y - Monitor.Top);
                    SetWindowPos(hwnd, -1, Monitor.Left, Monitor.Top, Monitor.Width, Monitor.Height, 0x0010);
                    Scale = GetDpiForWindow(hwnd) / 96.0;
                    LayoutPanel(); _ = controller.ActivateAsync(Cursor); return 0;
                case ClickMessage: HandleClick(new((int)wp, (int)lp)); return 0;
                case InvokeMessage:
                    while (commands.TryDequeue(out var command)) command();
                    return 0;
                case DismissMessage: controller.Dismiss(); return 0;
                case StateMessage:
                    bool changed = false;
                    while (updates.TryDequeue(out var update)) { ViewState = update; changed = true; }
                    if (!changed) return 0;
                    if (ViewState.Mode != LookupMode.Selection) ResetSelectionBackdrop();
                    if (scrollGeneration != ViewState.Generation) { ContentOffset = TranslationOffset = 0; ContextExpanded = false; contextReveal = 1; KillTimer(hwnd, ContextTimer); scrollGeneration = ViewState.Generation; }
                    if (ViewState.IsOpen) LayoutPanel();
                    router.Active = ViewState.IsOpen;
                    PresentState(hwnd); return 0;
                case HideMessage: captureHidden = true; ShowWindow(hwnd, 0); return 0;
                case RestoreMessage:
                    captureHidden = false;
                    var current = controller.State;
                    if (current.IsOpen && current.Generation == ViewState.Generation) PresentState(hwnd);
                    return 0;
                case 0x000F: Paint(hwnd); return 0;
                case 0x001A: case 0x031A: palette = OverlayPalette.SystemTheme(); InvalidateRect(hwnd, 0, false); return 0;
                case 0x0113 when (nuint)wp == ContextTimer:
                    double progress = Math.Clamp((Environment.TickCount64 - contextAnimationStart) / 180.0, 0, 1);
                    contextReveal = 1 - Math.Pow(1 - progress, 3);
                    if (progress >= 1) KillTimer(hwnd, ContextTimer);
                    LayoutPanel(); InvalidateRect(hwnd, 0, false); return 0;
                case 0x0113 when (nuint)wp == LoadingTimer:
                    InvalidateRect(hwnd, 0, false); return 0;
                case 0x0020: // WM_SETCURSOR, client area
                    if (((long)lp & 0xffff) == 1 && GetCursorPos(out var cursor))
                    {
                        UpdateCursor(new(cursor.X - Monitor.Left, cursor.Y - Monitor.Top));
                        return 1;
                    }
                    break;
                case 0x0200:
                    var nextHover = new Point((short)((long)lp & 0xffff), (short)(((long)lp >> 16) & 0xffff));
                    int previousControl = HoverControl(hover);
                    var previousWord = HoveredWord(hover);
                    hover = nextHover;
                    if (IsWindowVisible(hwnd) && new Rect(0, 0, Monitor.Width, Monitor.Height).Contains(hover)) UpdateCursor(hover);
                    if (previousControl != HoverControl(hover) || !ReferenceEquals(previousWord, HoveredWord(hover))) InvalidateRect(hwnd, 0, false);
                    return 0;
                case 0x020A:
                    ScrollWheel((short)(((long)wp >> 16) & 0xffff), new((short)((long)lp & 0xffff), (short)(((long)lp >> 16) & 0xffff)));
                    return 0;
                case 0x0014: return 1;
                case 0x0021: return 3;
                case 0x0010: router.Active = false; DestroyWindow(hwnd); return 0;
                case 0x0002: PostQuitMessage(0); return 0;
            }
        }
        catch (Exception error) { controller.Dismiss(); ShowWindow(hwnd, 0); AppEvidence.Write("overlay-dispatch-failure", error.GetType().Name); }
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    void UpdateCursor(Point local) => SetCursor(LoadCursor(0, HoveredWord(local) is null ? 32512 : 32649));
    internal void HideForCapture() { if (IsWindow(Hwnd)) SendMessage(Hwnd, HideMessage, 0, 0); }
    internal void RestoreAfterCapture() { if (IsWindow(Hwnd)) SendMessage(Hwnd, RestoreMessage, 0, 0); }
    void PresentState(nint hwnd)
    {
        // Capture completion is earlier than OCR completion. Neither the initial
        // loading state nor capture restoration has a frame worth presenting.
        bool hasFrame = ViewState.Context is not null || ViewState.Snapshot is not null || ViewState.Error is not null;
        UpdateLoadingAnimation(hwnd, !captureHidden && ViewState.IsOpen && hasFrame);
        if (!ViewState.IsOpen || captureHidden || !hasFrame) { ShowWindow(hwnd, 0); return; }
        if (!IsWindowVisible(hwnd))
        {
            // A hidden HWND cannot be painted reliably. Keep the layered window
            // transparent until the entire new frame has reached its surface.
            Require(SetLayeredWindowAttributes(hwnd, 0x00FF00FF, 0, 3), "overlay presentation preparation");
            ShowWindow(hwnd, 8);
            InvalidateRect(hwnd, 0, false); UpdateWindow(hwnd);
            Require(SetLayeredWindowAttributes(hwnd, 0x00FF00FF, 255, 1), "overlay presentation reveal");
            FrameRevealed?.Invoke();
        }
        else InvalidateRect(hwnd, 0, false);
        // Showing/updating a no-activate overlay need not send WM_SETCURSOR.
        // Replace any inherited busy cursor even when the mouse stays still.
        if (GetCursorPos(out var cursor) && Monitor.Contains(cursor))
            UpdateCursor(new(cursor.X - Monitor.Left, cursor.Y - Monitor.Top));
    }
    int HoverControl(Point point)
    {
        if (CloseBounds.Contains(point)) return 1;
        if (ContextBounds.Contains(point)) return 2;
        if (ViewState.Error is not null && RetryBounds.Contains(point)) return 3;
        if (ViewState.Context is not null && ViewState.Translation is null && !ViewState.IsTranslationLoading && ViewState.TranslationError is null && TranslationBounds.Contains(point)) return 4;
        if (ViewState.TranslationError is not null && TranslationRetryBounds.Contains(point)) return 5;
        if (ContentOverflow > 0 && ContentUpBounds.Contains(point)) return 6;
        if (ContentOverflow > 0 && ContentDownBounds.Contains(point)) return 7;
        if (TranslationOverflow > 0 && TranslationUpBounds.Contains(point)) return 8;
        if (TranslationOverflow > 0 && TranslationDownBounds.Contains(point)) return 9;
        return 0;
    }
    internal void LayoutPanel()
    {
        if (ViewState.Context is null && ViewState.Error is null)
        {
            Panel = RetryBounds = CloseBounds = ContextBounds = TranslationBounds = TranslationRetryBounds = default;
            ContentOverflow = TranslationOverflow = 0;
            return;
        }
        int width = Math.Min(Px(520), Monitor.Width - 32);
        // Header measurement needs the final width, but not the panel's screen position.
        Panel = new(0, 0, width, 0);
        int baseHeight = IsDefinitionLoading ? 196 : ViewState.Context is null ? 144 :
            (int)Math.Ceiling(DefinitionHeader() / Scale) + 40 + Math.Min(260, MeasureDefinitionHeight(width));
        if (HasRetryFooter) baseHeight += 56;
        int height = Math.Min(Px(baseHeight + (IsDefinitionLoading ? 0 : TranslationExtraHeight(width))), Monitor.Height - 32);
        int left = Math.Clamp(Cursor.X - Monitor.Left + 24, 16, Monitor.Width - width - 16);
        int top = Math.Clamp(Cursor.Y - Monitor.Top + 24, 16, Monitor.Height - height - 16);
        Panel = new(left, top, left + width, top + height);
        if (ViewState.Mode == LookupMode.Selection && ViewState.Snapshot is not null) PlaceSelectionPanel();
        LayoutActions();
        if (IsDefinitionLoading)
        {
            ContextBounds = TranslationBounds = TranslationRetryBounds = default;
            ContentUpBounds = ContentDownBounds = TranslationUpBounds = TranslationDownBounds = default;
            ContentOffset = TranslationOffset = ContentOverflow = TranslationOverflow = 0;
        }
    }
    int Px(double value) => Math.Max(1, (int)Math.Round(value * Scale));
    bool HasRetryFooter => ViewState.Error is not null || ViewState.TranslationError is not null;
    void LayoutActions()
    {
        if (Panel.Width <= 0) return;
        RetryBounds = new(Panel.Left + Px(20), Panel.Bottom - Px(52), Math.Min(Panel.Left + Px(148), Panel.Left + Panel.Width / 2 - Px(8)), Panel.Bottom - Px(16));
        CloseBounds = new(Panel.Right - Px(52), Panel.Top + Px(12), Panel.Right - Px(16), Panel.Top + Px(48));
    }
    internal void HandleClick(Point screen)
    {
        var local = new Point(screen.X - Monitor.Left, screen.Y - Monitor.Top);
        if (CloseBounds.Contains(local)) { controller.Dismiss(); return; }
        bool handled = false;
        SelectionClick(screen, ref handled); if (handled) return;
        if (IsDefinitionLoading)
        {
            if (!Panel.Contains(local)) controller.Dismiss();
            return;
        }
        if (ContextBounds.Contains(local))
        {
            ContextExpanded = !ContextExpanded;
            KillTimer(Hwnd, ContextTimer);
            contextReveal = 1;
            if (ContextExpanded && SystemParametersInfo(0x1042, 0, out bool animations, 0) && animations)
            {
                contextReveal = .08;
                contextAnimationStart = Environment.TickCount64;
                if (SetTimer(Hwnd, ContextTimer, 16, 0) == 0) contextReveal = 1;
            }
            ContentOffset = 0; LayoutPanel(); InvalidateRect(Hwnd, 0, false); return;
        }
        if (ScrollClick(local)) return;
        TranslationClick(local, ref handled); if (handled) return;
        if (ViewState.Error is not null && RetryBounds.Contains(local)) { _ = controller.RetryAsync(); return; }
        if (!Panel.Contains(local)) controller.Dismiss();
    }
    internal void Paint(nint hwnd)
    {
        var presented = BeginPaint(hwnd, out var ps);
        try
        {
            EnsureBackBuffer(presented);
            Fill(backDc, new(0, 0, backWidth, backHeight), 0x00FF00FF);
            BackgroundPainted?.Invoke(presented);
            DrawFrame(backDc);
            Require(BitBlt(presented, 0, 0, backWidth, backHeight, backDc, 0, 0, 0x00CC0020), "overlay frame presentation");
        }
        finally { EndPaint(hwnd, ref ps); }
    }
    void EnsureBackBuffer(nint presented)
    {
        int width = Math.Max(1, Monitor.Width), height = Math.Max(1, Monitor.Height);
        if (backDc != 0 && backWidth == width && backHeight == height) return;
        ReleaseBackBuffer();
        backDc = CreateCompatibleDC(presented); Require(backDc != 0, "overlay buffer DC");
        backBitmap = CreateCompatibleBitmap(presented, width, height); Require(backBitmap != 0, "overlay buffer bitmap");
        backOriginal = SelectObject(backDc, backBitmap); backWidth = width; backHeight = height;
    }
    void ReleaseBackBuffer()
    {
        if (backDc != 0) { SelectObject(backDc, backOriginal); DeleteDC(backDc); backDc = 0; }
        if (backBitmap != 0) { DeleteObject(backBitmap); backBitmap = 0; }
    }
    void DrawFrame(nint dc)
    {
        if (!ViewState.IsOpen) return;
        SetBkMode(dc, 1);
        PaintLookupBackdrop(dc);
        if (Panel.Width <= 0) return;
        LayoutActions();
        Rounded(dc, Panel, palette.Surface, palette.Stroke, Px(8));
        if (IsDefinitionLoading)
        {
            PaintDefinitionSkeleton(dc);
            ButtonBox(dc, CloseBounds, "\uE8BB", false, true);
            return;
        }
        var title = new Rect(Panel.Left + Px(18), Panel.Top + Px(10), CloseBounds.Left - Px(8), Panel.Top + Px(42));
        Text(dc, title, DefinitionTitle(ViewState), 24, 600, palette.Text, 0x20 | 0x8000);
        ButtonBox(dc, CloseBounds, "\uE8BB", false, true);
        int contentTop = Panel.Top + DefinitionHeader(dc);
        int contentBottom = HasRetryFooter ? RetryBounds.Top - Px(12) : Panel.Bottom - Px(16);
        var content = new Rect(Panel.Left + Px(6), contentTop, Panel.Right - Px(6), TranslationContentBottom(contentBottom));
        ScrollRuns(dc, content, DefinitionRuns(), false);
        if (HasRetryFooter)
        {
            var separator = new Rect(Panel.Left + Px(20), RetryBounds.Top - Px(8), Panel.Right - Px(20), RetryBounds.Top - Px(8) + 1);
            Fill(dc, separator, palette.Stroke);
        }
        if (ViewState.Error is not null) ButtonBox(dc, RetryBounds, "Retry definition", true);
        PaintTranslation(dc);
    }
    [DllImport("gdi32.dll", SetLastError = true)] static extern nint CreateCompatibleBitmap(nint dc, int width, int height);
    [DllImport("gdi32.dll", SetLastError = true)] static extern bool BitBlt(nint dest, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);
    internal static void Fill(nint dc, Rect rect, uint color)
    { var brush = CreateSolidBrush(color); try { FillRect(dc, ref rect, brush); } finally { DeleteObject(brush); } }
    internal static void Box(nint dc, Rect rect, string text, uint color)
    { Fill(dc, rect, color); rect.Left += 16; rect.Top += 12; rect.Right -= 16; DrawText(dc, text, text.Length, ref rect, 0x0010 | 0x0800); }
    internal static void Rounded(nint dc, Rect rect, uint color, uint stroke, int radius)
    {
        var brush = CreateSolidBrush(color); var pen = CreatePen(0, 1, stroke);
        var oldBrush = SelectObject(dc, brush); var oldPen = SelectObject(dc, pen);
        try { RoundRect(dc, rect.Left, rect.Top, rect.Right, rect.Bottom, radius * 2, radius * 2); }
        finally { SelectObject(dc, oldBrush); SelectObject(dc, oldPen); DeleteObject(brush); DeleteObject(pen); }
    }
    void Text(nint dc, Rect area, string text, double size, int weight, uint color, uint format = 0x10)
        => textRenderer.Draw(dc, area, text, (float)(size * Scale), weight, color, format);
    void ButtonBox(nint dc, Rect area, string label, bool accent, bool symbol = false)
    {
        bool hovered = area.Contains(hover);
        Rounded(dc, area, accent ? palette.Accent : hovered ? palette.Card : palette.Surface, accent ? palette.Accent : symbol ? palette.Surface : palette.Stroke, Px(4));
        if (symbol)
            textRenderer.Draw(dc, area, label, (float)(12 * Scale), 400, palette.Text, 0x1 | 0x4 | 0x20, symbol: true);
        else Text(dc, area, label, 14, 400, accent ? palette.OnAccent : palette.Text, 0x1 | 0x4 | 0x20);
    }
    sealed record TextRun(string Value, double Size, int Weight, uint Color, double Gap = 10, bool Expander = false, bool ContextText = false, int ItalicStart = -1);
    List<TextRun> DefinitionRuns()
    {
        var runs = new List<TextRun>();
        if (ViewState.Context is null)
            runs.Add(new(ViewState.IsLoading ? "Recognizing text…" : "No word found. Point at an English word and try again.", 16, 400, palette.Text));
        else
        {
            if (ViewState.Definition is { } definition)
                runs.Add(new(definition.Definition, 16, 400, palette.Text));
            if (ViewState.Definition?.Synonyms is { Length: > 0 } synonyms)
                runs.Add(new("Synonyms: " + string.Join(", ", synonyms), 14, 400, palette.Secondary, ItalicStart: 10));
            runs.Add(new("Context", 13, 600, palette.Secondary, 0, Expander: true));
            if (ContextExpanded) runs.Add(new(ViewState.Context.Text, 14, 400, palette.Secondary, 0, ContextText: true));
        }
        if (ViewState.Error is not null) runs.Add(new(ViewState.Error, 14, 400, palette.Error));
        return runs;
    }
    int MeasureDefinitionHeight(int width)
    {
        palette ??= OverlayPalette.SystemTheme();
        var dc = GetDC(Hwnd);
        try
        {
            var runs = DefinitionRuns();
            return (int)Math.Ceiling((MeasureRuns(dc, runs, Math.Max(1, width - Px(76))).Sum() + runs.Take(runs.Count - 1).Sum(r => r.Gap * Scale)) / Scale);
        }
        finally { ReleaseDC(Hwnd, dc); }
    }
    List<int> MeasureRuns(nint dc, List<TextRun> runs, int width)
    {
        var heights = new List<int>();
        foreach (var run in runs)
        {
            int height = run.Expander ? Px(44) : textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight,
                Math.Max(1, width - (run.ContextText ? Px(32) : 0)), run.ContextText) + (run.ContextText ? Px(32) : 0);
            heights.Add(run.ContextText ? (int)Math.Ceiling(height * contextReveal) : height);
        }
        return heights;
    }
    void ScrollRuns(nint dc, Rect area, List<TextRun> runs, bool translation)
    {
        if (!translation) ContextBounds = default;
        int controls = Px(40), pad = Px(12);
        var viewport = new Rect(area.Left + pad, area.Top + pad, area.Right - controls - pad, area.Bottom - pad);
        var heights = MeasureRuns(dc, runs, Math.Max(1, viewport.Width));
        int total = heights.Sum() + runs.Take(Math.Max(0, runs.Count - 1)).Sum(run => (int)(run.Gap * Scale));
        int overflow = Math.Max(0, total - Math.Max(0, viewport.Height));
        int offset = Math.Clamp(translation ? TranslationOffset : ContentOffset, 0, overflow);
        var up = new Rect(area.Right - controls, area.Top + pad, area.Right - Px(4), area.Top + pad + Px(32));
        var down = new Rect(up.Left, area.Bottom - pad - Px(32), up.Right, area.Bottom - pad);
        if (translation) { TranslationOffset = offset; TranslationOverflow = overflow; TranslationUpBounds = up; TranslationDownBounds = down; }
        else { ContentOffset = offset; ContentOverflow = overflow; ContentUpBounds = up; ContentDownBounds = down; }
        int saved = SaveDC(dc);
        try
        {
            IntersectClipRect(dc, viewport.Left, viewport.Top, viewport.Right, viewport.Bottom);
            int y = viewport.Top - offset;
            for (int i = 0; i < runs.Count; i++)
            {
                var run = runs[i];
                if (run.Expander)
                {
                    var bounds = new Rect(viewport.Left, y, overflow > 0 ? viewport.Right : area.Right - pad, y + heights[i]);
                    // The header spans the row; scroll buttons stay outside the text viewport.
                    RestoreDC(dc, saved); saved = SaveDC(dc);
                    IntersectClipRect(dc, bounds.Left, viewport.Top, bounds.Right, viewport.Bottom);
                    var card = new Rect(bounds.Left, bounds.Top, bounds.Right,
                        bounds.Bottom + (ContextExpanded && i + 1 < heights.Count ? heights[i + 1] : 0));
                    // Both tones share the rounded geometry; only the header reacts to hover.
                    textRenderer.Rounded(dc, card, bounds.Contains(hover) ? palette.ContextHover : palette.Card,
                        palette.Stroke, (float)(4 * Scale), ContextExpanded ? palette.ContextBody : null, bounds.Height);
                    Text(dc, new(bounds.Left + Px(16), bounds.Top, bounds.Right - Px(40), bounds.Bottom), "Context", 13, 600, palette.Secondary, 0x20 | 0x4);
                    textRenderer.Draw(dc, new(bounds.Right - Px(36), bounds.Top, bounds.Right - Px(12), bounds.Bottom), ContextExpanded ? "\uE70E" : "\uE70D", (float)(10 * Scale), 400, palette.Text, 0x1 | 0x4 | 0x20, symbol: true);
                    ContextBounds = new(bounds.Left, Math.Max(bounds.Top, viewport.Top), bounds.Right, Math.Min(bounds.Bottom, viewport.Bottom));
                    RestoreDC(dc, saved); saved = SaveDC(dc);
                    IntersectClipRect(dc, viewport.Left, viewport.Top, viewport.Right, viewport.Bottom);
                }
                else if (run.ContextText && ViewState.Context is { } context)
                    textRenderer.Draw(dc, new(viewport.Left + Px(16), y + Px(16), viewport.Right - Px(16), y + heights[i] - Px(16)), run.Value,
                        (float)(run.Size * Scale), run.Weight, run.Color, 0x10, highlightStart: context.TargetStart,
                        highlightWord: context.Word, italic: true);
                else textRenderer.Draw(dc, new(viewport.Left, y, viewport.Right, y + heights[i]), run.Value,
                    (float)(run.Size * Scale), run.Weight, run.Color, 0x10, italicStart: run.ItalicStart);
                y += heights[i] + (int)(run.Gap * Scale);
            }
        }
        finally { RestoreDC(dc, saved); }
        if (overflow > 0)
        {
            ButtonBox(dc, up, "\uE70E", false, true); ButtonBox(dc, down, "\uE70D", false, true);
        }
    }
    bool ScrollClick(Point local)
    {
        int step = Math.Max(1, (int)(120 * Scale));
        if (ContentOverflow > 0 && ContentUpBounds.Contains(local)) ContentOffset = Math.Max(0, ContentOffset - step);
        else if (ContentOverflow > 0 && ContentDownBounds.Contains(local)) ContentOffset = Math.Min(ContentOverflow, ContentOffset + step);
        else if (TranslationOverflow > 0 && TranslationUpBounds.Contains(local)) TranslationOffset = Math.Max(0, TranslationOffset - step);
        else if (TranslationOverflow > 0 && TranslationDownBounds.Contains(local)) TranslationOffset = Math.Min(TranslationOverflow, TranslationOffset + step);
        else return false;
        InvalidateRect(Hwnd, 0, false); return true;
    }
    void ScrollWheel(int delta, Point screen)
    {
        var local = new Point(screen.X - Monitor.Left, screen.Y - Monitor.Top);
        if (!Panel.Contains(local)) return;
        int step = (int)Math.Round(delta / 120.0 * Px(72));
        if (TranslationBounds.Contains(local)) TranslationOffset = Math.Clamp(TranslationOffset - step, 0, TranslationOverflow);
        else ContentOffset = Math.Clamp(ContentOffset - step, 0, ContentOverflow);
        InvalidateRect(Hwnd, 0, false);
    }
    [DllImport("gdi32.dll")] static extern int SaveDC(nint dc);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);
    [DllImport("gdi32.dll")] static extern bool RoundRect(nint dc, int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);
    [DllImport("gdi32.dll")] static extern bool RestoreDC(nint dc, int saved);
    [DllImport("gdi32.dll")] static extern int IntersectClipRect(nint dc, int left, int top, int right, int bottom);
    internal static string DefinitionTitle(LookupState state) => state.Definition?.Headword ?? state.Context?.Word ?? "Lexnip";

    internal static string DefinitionText(Lexnip.Connection.WordDefinition definition)
    {
        var details = new List<string> { definition.PartOfSpeech };
        if (definition.Ipa is not null) details.Add("/" + definition.Ipa.Trim('/') + "/");
        if (definition.CefrLevel is not null) details.Add(definition.CefrLevel);
        details.AddRange(definition.UsageLabels);
        return definition.Headword + "\n" + string.Join(" · ", details) + "\n\n" + definition.Definition +
            (definition.Synonyms.Length > 0 ? "\n\nSynonyms: " + string.Join(", ", definition.Synonyms) : "");
    }
    // Separate adapters handle selection and translation interactions.
    partial void InitializeSelection();
    partial void InitializeTranslation();
    partial void SelectionClick(Point screen, ref bool handled);
    partial void TranslationClick(Point local, ref bool handled);
    partial void PaintLookupBackdrop(nint dc);
    partial void PaintTranslation(nint dc);
    private partial int TranslationExtraHeight(int width);
    private partial int TranslationContentBottom(int fallback);
    public void Dispose()
    {
        controller.Changed -= StateChanged;
        if (!thread.IsAlive) return;
        PostMessage(Hwnd, 0x0010, 0, 0);
        if (!thread.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("Overlay hooks did not shut down.");
    }
}
