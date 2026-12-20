using System.Runtime.InteropServices;
using Lexnip.Connection;
using Vortice.DirectWrite;
using System.Text.RegularExpressions;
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
    internal Rect Monitor;
    internal LayoutSnapshot Layout { get; private set; } = new();
    internal Rect Panel => Layout.Panel;
    internal Rect RetryBounds => Layout.Retry;
    internal Rect ContextBounds => Layout.Content?.Context ?? default;
    internal Rect VietnameseMeaningBounds => Layout.Content?.VietnameseMeaning ?? default;
    internal Rect UsageBounds => Layout.Content?.Usage ?? default;
    internal bool ContextExpanded, VietnameseMeaningExpanded, UsageExpanded;
    double contextReveal = 1;
    long contextAnimationStart;
    const nuint ContextTimer = 41, LoadingTimer = 42, GamepadTimer = 43;
    const int OverlayExtendedStyle = 0x08080088, MouseTransparent = 0x20, ExtendedStyleIndex = -20;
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
    internal Rect ContentUpBounds => Layout.Content?.Up ?? default;
    internal Rect ContentDownBounds => Layout.Content?.Down ?? default;
    internal Rect TranslationUpBounds => Layout.Translated?.Up ?? default;
    internal Rect TranslationDownBounds => Layout.Translated?.Down ?? default;
    internal int ContentOverflow => Layout.Content?.Overflow ?? 0;
    internal int TranslationOverflow => Layout.Translated?.Overflow ?? 0;
    internal int ContentOffset, TranslationOffset;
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
            Hwnd = CreateWindowEx(OverlayExtendedStyle, wc.ClassName!, "Lexnip", 0x80000000, 0, 0, 1, 1, 0, 0, instance, 0);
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
            ReleaseGameFreeze();
            StopGamepadInput();
            CloseGamepadFocusWindow();
            var mouseRemoved = mouseHook == 0 || UnhookWindowsHookEx(mouseHook);
            var keyRemoved = keyHook == 0 || UnhookWindowsHookEx(keyHook);
            HooksRemoved = mouseRemoved && keyRemoved;
            if (IsWindow(Hwnd)) DestroyWindow(Hwnd);
            ResetSelectionBackdrop(); ReleaseBackBuffer(); textRenderer?.Dispose();
            updates.Clear(); ViewState = new(0, LookupMode.Closed); Layout = new();
            ContentOffset = TranslationOffset = 0;
            AppEvidence.Write("overlay-cleanup", $"hooksRemoved={HooksRemoved}; windowExists={IsWindow(Hwnd)}");
        }
    }
    internal nint MouseHook(int code, nint wp, nint lp)
    {
        if (code < 0) return CallNextHookEx(mouseHook, code, wp, lp);
        var data = Marshal.PtrToStructure<MouseData>(lp);
        bool routingEnabled = gamepadPhase == GamepadPhase.Idle;
        bool inputAvailable = routingEnabled && OwnsInput(data.Point);
        if ((uint)wp == 0x0200 && router.Active && inputAvailable)
            PostMessage(Hwnd, 0x0200, 0, (nint)(((data.Point.Y - Monitor.Top) << 16) | ((data.Point.X - Monitor.Left) & 0xffff)));
        if ((uint)wp == 0x020A && router.Active && inputAvailable && Panel.Contains(new(data.Point.X - Monitor.Left, data.Point.Y - Monitor.Top)))
        {
            PostMessage(Hwnd, 0x020A, (nint)data.Data, (nint)((data.Point.Y << 16) | (data.Point.X & 0xffff)));
            return 1;
        }
        bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
        var route = router.Mouse((uint)wp, (int)(data.Data >> 16), Down(0x11), Down(0x12), Down(0x10), Down(0x5B) || Down(0x5C),
            data.Point, inputAvailable, routingEnabled);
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
            bool inputAvailable = GamepadOwnsFocus() ||
                (!freezeEnding && gameFreeze is { IsReleased: false } && GetForegroundWindow() == sourceWindow) ||
                !GetCursorPos(out var cursor) || OwnsInput(cursor);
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
    static LookupApplication? CaptureSourceApplication(nint window)
    {
        var executable = WindowExecutableName(window);
        var title = WindowTitle(window);
        return executable is null && title is null ? null : new(executable, title);
    }
    nint WndProc(nint hwnd, uint msg, nint wp, nint lp)
    {
        try
        {
            switch (msg)
            {
                case ActivateMessage:
                    if (gamepadPhase != GamepadPhase.Idle) return 0;
                    var point = new Point((int)wp, (int)lp);
                    ShowWindow(hwnd, 0);
                    var source = GetAncestor(WindowFromPoint(point), 2);
                    // Refreshing the same frozen window keeps the scene at the same point.
                    if (source != sourceWindow || source != FreezeForeground()) ReleaseGameFreeze();
                    PrepareActivation(point, MonitorBounds(point), source);
                    _ = controller.ActivateAsync(Cursor, onFrameCaptured: RequestMouseFreeze(), sourceApplication: CaptureSourceApplication(source));
                    return 0;
                case ClickMessage:
                    if (gamepadPhase == GamepadPhase.Idle) HandleClick(new((int)wp, (int)lp));
                    return 0;
                case InvokeMessage:
                    while (commands.TryDequeue(out var command)) command();
                    return 0;
                case DismissMessage: if (!RequestGamepadDismiss()) controller.Dismiss(); return 0;
                case StateMessage:
                    bool changed = false;
                    while (updates.TryDequeue(out var update)) { ViewState = update; changed = true; }
                    if (!changed) return 0;
                    if (ViewState.Mode != LookupMode.Selection) ResetSelectionBackdrop();
                    if (scrollGeneration != ViewState.Generation)
                    {
                        ContentOffset = TranslationOffset = 0;
                        ContextExpanded = VietnameseMeaningExpanded = UsageExpanded = false;
                        contextReveal = 1;
                        KillTimer(hwnd, ContextTimer);
                        scrollGeneration = ViewState.Generation;
                    }
                    LayoutPanel();
                    router.Active = ViewState.IsOpen;
                    PresentState(hwnd); return 0;
                case GamepadCapturedMessage: RequestGamepadFocus(wp); return 0;
                case MouseCapturedMessage: OnMouseFrameCaptured(wp); return 0;
                case HideMessage: captureHidden = true; ShowWindow(hwnd, 0); return 0;
                case RestoreMessage:
                    captureHidden = false;
                    var current = controller.State;
                    if (current.IsOpen && current.Generation == ViewState.Generation) PresentState(hwnd);
                    return 0;
                case 0x000F: Paint(hwnd); return 0;
                case 0x001A: case 0x031A:
                    palette = OverlayPalette.SystemTheme(); LayoutPanel(Panel); InvalidateRect(hwnd, 0, false); return 0;
                case 0x0113:
                    switch ((nuint)wp)
                    {
                        case ContextTimer:
                            double progress = Math.Clamp((Environment.TickCount64 - contextAnimationStart) / 180.0, 0, 1);
                            contextReveal = 1 - Math.Pow(1 - progress, 3);
                            if (progress >= 1) KillTimer(hwnd, ContextTimer);
                            LayoutPanel(); InvalidateRect(hwnd, 0, false); return 0;
                        case LoadingTimer:
                            InvalidateRect(hwnd, 0, false); return 0;
                        case GamepadTimer:
                            TickGamepad(); return 0;
                        case GameFreezeTimer:
                            TickGameFreeze(); return 0;
                    }
                    break;
                case 0x0020: // WM_SETCURSOR, client area
                    if (((long)lp & 0xffff) == 1 && GetCursorPos(out var cursor))
                    {
                        UpdateCursor(new(cursor.X - Monitor.Left, cursor.Y - Monitor.Top));
                        return 1;
                    }
                    break;
                case 0x0200:
                    if (gamepadPhase != GamepadPhase.Idle) return 0;
                    var nextHover = new Point((short)((long)lp & 0xffff), (short)(((long)lp >> 16) & 0xffff));
                    int previousControl = HoverControl(hover);
                    var previousWord = HoveredWord(hover);
                    hover = nextHover;
                    if (IsWindowVisible(hwnd) && new Rect(0, 0, Monitor.Width, Monitor.Height).Contains(hover)) UpdateCursor(hover);
                    if (previousControl != HoverControl(hover) || !ReferenceEquals(previousWord, HoveredWord(hover))) InvalidateRect(hwnd, 0, false);
                    return 0;
                case 0x020A:
                    if (gamepadPhase == GamepadPhase.Idle)
                        ScrollWheel((short)(((long)wp >> 16) & 0xffff), new((short)((long)lp & 0xffff), (short)(((long)lp >> 16) & 0xffff)));
                    return 0;
                case 0x0014: return 1;
                case 0x0021: return 3;
                case 0x0010: router.Active = false; DestroyWindow(hwnd); return 0;
                case 0x0002: PostQuitMessage(0); return 0;
            }
        }
        catch (Exception error)
        {
            if (gamepadPhase != GamepadPhase.Idle) EndGamepadLookup(restoreFocus: false);
            else { ReleaseGameFreeze(); controller.Dismiss(); ShowWindow(hwnd, 0); }
            AppEvidence.Write("overlay-dispatch-failure", error.GetType().Name);
        }
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    void PrepareActivation(Point point, Rect monitor, nint source)
    {
        // Retire the old frame before moving or starting the fresh capture.
        ShowWindow(Hwnd, 0);
        // The layered gamepad overlay must not be a mouse target after the hook passes a press through.
        int style = OverlayExtendedStyle | (gamepadPhase == GamepadPhase.Idle ? 0 : MouseTransparent);
        Require(SetWindowLongPtr(Hwnd, ExtendedStyleIndex, style) != 0, "overlay input style");
        Cursor = point; Monitor = monitor; router.Bounds = monitor; router.Active = true; sourceWindow = source;
        hover = new(point.X - monitor.Left, point.Y - monitor.Top);
        SetWindowPos(Hwnd, -1, monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0x0010);
        Scale = GetDpiForWindow(Hwnd) / 96.0;
        LayoutPanel();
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
        if (!ViewState.IsOpen)
        {
            if (!RequestGamepadDismiss()) { ReleaseGameFreeze(); ShowWindow(hwnd, 0); }
            return;
        }
        if (gamepadPhase != GamepadPhase.Idle && ViewState is { Error: not null, Context: null })
        {
            RequestGamepadDismiss();
            return;
        }
        if (ViewState is { Error: not null, Context: null }) ReleaseGameFreeze();
        if (captureHidden || !hasFrame) { ShowWindow(hwnd, 0); return; }
        if (!GamepadCanPresent() || !GameFreezeCanPresent()) return;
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
        if (gamepadPhase == GamepadPhase.Idle && GetCursorPos(out var cursor) && Monitor.Contains(cursor))
            UpdateCursor(new(cursor.X - Monitor.Left, cursor.Y - Monitor.Top));
    }
    int HoverControl(Point point)
    {
        if (VietnameseMeaningBounds.Contains(point)) return 10;
        if (UsageBounds.Contains(point)) return 11;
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
    int Px(double value) => Math.Max(1, (int)Math.Round(value * Scale));
    bool HasRetryFooter => ViewState.Error is not null || ViewState.TranslationError is not null;
    internal void HandleClick(Point screen)
    {
        var local = new Point(screen.X - Monitor.Left, screen.Y - Monitor.Top);
        bool handled = false;
        SelectionClick(screen, ref handled); if (handled) return;
        if (IsDefinitionLoading)
        {
            if (!Panel.Contains(local)) controller.Dismiss();
            return;
        }
        if (VietnameseMeaningBounds.Contains(local))
        {
            VietnameseMeaningExpanded = !VietnameseMeaningExpanded;
            LayoutPanel(); InvalidateRect(Hwnd, 0, false); return;
        }
        if (UsageBounds.Contains(local))
        {
            UsageExpanded = !UsageExpanded;
            LayoutPanel();
            if (UsageExpanded && Layout.Content is { Overflow: > 0 } content)
            {
                var row = content.Runs.First(item => item.Run.IsExpander && item.Run.Section == DefinitionSection.Usage);
                ContentOffset += row.Bounds.Top - content.Viewport.Top;
                LayoutPanel(Panel);
            }
            InvalidateRect(Hwnd, 0, false); return;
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
        if (ViewState.Error is not null && RetryBounds.Contains(local))
        {
            bool allowRecapture = gamepadPhase == GamepadPhase.Idle;
            _ = controller.RetryAsync(allowRecapture,
                onFrameCaptured: allowRecapture && ViewState.Context is null ? RequestMouseFreeze() : null);
            return;
        }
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
            if (ViewState.IsOpen) PaintGamepadPointer(backDc);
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
        Rounded(dc, Panel, palette.Surface, palette.Stroke, Px(8));
        if (IsDefinitionLoading)
        {
            PaintDefinitionSkeleton(dc);
            return;
        }
        var title = new Rect(Panel.Left + Px(18), Panel.Top + Px(10), Panel.Right - Px(18), Panel.Top + Px(42));
        Text(dc, title, DefinitionTitle(ViewState), 24, 600, palette.Text, 0x20 | 0x8000);
        PaintHeader(dc, Layout.Header!);
        ScrollRuns(dc, Layout.Content!);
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
    internal enum DefinitionSection { None, VietnameseMeaning, Usage, Context }
    internal sealed record TextRun(string Value, double Size, int Weight, uint Color, double Gap = 10,
        DefinitionSection Section = DefinitionSection.None, bool SectionBody = false, int ItalicStart = -1,
        Lexnip.Connection.TranslationHighlight? Highlight = null, TextRange[]? BoldRanges = null, bool Bullet = false)
    {
        internal bool IsExpander => Section != DefinitionSection.None && !SectionBody;
        internal bool IsContextText => Section == DefinitionSection.Context && SectionBody;
    }
    List<TextRun> DefinitionRuns()
    {
        var runs = new List<TextRun>();
        if (ViewState.Context is null)
            runs.Add(new(ViewState.IsLoading ? "Recognizing text…" : "No word found. Point at an English word and try again.", 16, 400, palette.Text));
        else
        {
            if (ViewState.Definition is { } definition)
            {
                runs.Add(new(definition.Definition, 16, 400, palette.Text));
                if (definition.Synonyms is { Length: > 0 } synonyms)
                    runs.Add(new("Synonyms: " + string.Join(", ", synonyms), 14, 400, palette.Secondary, ItalicStart: 10));
                runs.Add(new("Vietnamese meaning", 13, 600, palette.Secondary, VietnameseMeaningExpanded ? 0 : 8, DefinitionSection.VietnameseMeaning));
                if (VietnameseMeaningExpanded)
                    runs.Add(new(definition.VietnameseMeaning ?? "Vietnamese meaning unavailable", 16, 400, palette.Text, 8,
                        DefinitionSection.VietnameseMeaning, SectionBody: true));
                if (definition.UsageNote is not null || definition.Examples is { Length: > 0 })
                {
                    runs.Add(new("Usage & examples", 13, 600, palette.Secondary, UsageExpanded ? 0 : 8, DefinitionSection.Usage));
                    if (UsageExpanded)
                    {
                        if (definition.UsageNote is { } note)
                        {
                            runs.Add(new("When to use it", 14, 600, palette.Text, 4, DefinitionSection.Usage, SectionBody: true));
                            runs.Add(new(note, 15, 400, palette.Text, definition.Examples is { Length: > 0 } ? 16 : 8,
                                DefinitionSection.Usage, SectionBody: true));
                        }
                        if (definition.Examples is { Length: > 0 } examples)
                        {
                            runs.Add(new("Example sentences", 14, 600, palette.Text, 4, DefinitionSection.Usage, SectionBody: true));
                            var forms = new[] { definition.Headword, definition.Word }.Where(word => !string.IsNullOrWhiteSpace(word))
                                .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(word => word.Length).Select(Regex.Escape);
                            var pattern = @"\b(?:" + string.Join("|", forms) + @")\b";
                            foreach (var example in examples)
                            {
                                var bold = Regex.Matches(example, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                                    .Select(match => new TextRange((uint)match.Index, (uint)match.Length)).ToArray();
                                runs.Add(new(example, 15, 400, palette.Text, 8, DefinitionSection.Usage, SectionBody: true, BoldRanges: bold, Bullet: true));
                            }
                        }
                    }
                }
            }
            runs.Add(new("Context", 13, 600, palette.Secondary, 0, DefinitionSection.Context));
            if (ContextExpanded)
                runs.Add(new(ViewState.Context.Text, 14, 400, palette.Secondary, 0, DefinitionSection.Context, SectionBody: true));
        }
        if (ViewState.Error is not null) runs.Add(new(ViewState.Error, 14, 400, palette.Error));
        return runs;
    }
    int MeasureDefinitionHeight(int width)
    {
        palette ??= OverlayPalette.SystemTheme();
        var runs = DefinitionRuns();
        return (int)Math.Ceiling((MeasureRuns(runs, Math.Max(1, width - Px(76))).Sum() + runs.Take(runs.Count - 1).Sum(r => r.Gap * Scale)) / Scale);
    }
    List<int> MeasureRuns(List<TextRun> runs, int width)
    {
        var heights = new List<int>();
        for (int i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            var (top, bottom) = SectionBodyPadding(runs, i);
            int widthPadding = (run.SectionBody ? 2 * Px(16) : 0) + BulletIndent(run);
            int height = run.IsExpander ? Px(44) : textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight,
                Math.Max(1, width - widthPadding), run.IsContextText, run.BoldRanges) + top + bottom;
            heights.Add(run.IsContextText ? (int)Math.Ceiling(height * contextReveal) : height);
        }
        return heights;
    }
    void ScrollRuns(nint dc, ScrollLayout layout)
    {
        var viewport = layout.Viewport;
        int saved = SaveDC(dc);
        try
        {
            IntersectClipRect(dc, viewport.Left, viewport.Top, viewport.Right, viewport.Bottom);
            foreach (var positioned in layout.Runs)
            {
                var run = positioned.Run;
                var bounds = positioned.Bounds;
                if (run.IsExpander)
                {
                    // The header spans the row; scroll buttons stay outside the text viewport.
                    RestoreDC(dc, saved); saved = SaveDC(dc);
                    IntersectClipRect(dc, bounds.Left, viewport.Top, bounds.Right, viewport.Bottom);
                    // Both tones share the rounded geometry; only the header reacts to hover.
                    bool expanded = positioned.Card.Bottom > bounds.Bottom;
                    textRenderer.Rounded(dc, positioned.Card, bounds.Contains(hover) ? palette.ContextHover : palette.Card,
                        palette.Stroke, (float)(4 * Scale), expanded ? palette.ContextBody : null, bounds.Height);
                    Text(dc, new(bounds.Left + Px(16), bounds.Top, bounds.Right - Px(40), bounds.Bottom), run.Value, run.Size, run.Weight, run.Color, 0x20 | 0x4);
                    textRenderer.Draw(dc, new(bounds.Right - Px(36), bounds.Top, bounds.Right - Px(12), bounds.Bottom), expanded ? "\uE70E" : "\uE70D", (float)(10 * Scale), 400, palette.Text, 0x1 | 0x4 | 0x20, symbol: true);
                    RestoreDC(dc, saved); saved = SaveDC(dc);
                    IntersectClipRect(dc, viewport.Left, viewport.Top, viewport.Right, viewport.Bottom);
                }
                else if (run.IsContextText && ViewState.Context is { } context)
                    textRenderer.Draw(dc, bounds, run.Value,
                        (float)(run.Size * Scale), run.Weight, run.Color, 0x10, highlightStart: context.TargetStart,
                        highlightWord: context.Word, italic: true);
                else
                {
                    if (run.Bullet)
                        Text(dc, new(bounds.Left - BulletIndent(run), bounds.Top, bounds.Left, bounds.Bottom),
                            "•", run.Size, run.Weight, palette.Secondary, 0x20);
                    textRenderer.Draw(dc, bounds, run.Value,
                        (float)(run.Size * Scale), run.Weight, run.Color, 0x10, italicStart: run.ItalicStart,
                        highlightStart: run.Highlight?.Start ?? -1, highlightWord: run.Highlight?.Text, boldRanges: run.BoldRanges);
                }
            }
        }
        finally { RestoreDC(dc, saved); }
        if (layout.Overflow > 0)
        {
            ButtonBox(dc, layout.Up, "\uE70E", false, true); ButtonBox(dc, layout.Down, "\uE70D", false, true);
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
        LayoutPanel(Panel); InvalidateRect(Hwnd, 0, false); return true;
    }
    void ScrollWheel(int delta, Point screen) => ScrollAt((int)Math.Round(delta / 120.0 * Px(72)),
        new(screen.X - Monitor.Left, screen.Y - Monitor.Top));
    void ScrollAt(int step, Point local)
    {
        if (!Panel.Contains(local)) return;
        var (content, translation) = (ContentOffset, TranslationOffset);
        if (TranslationBounds.Contains(local)) TranslationOffset = Math.Clamp(TranslationOffset - step, 0, TranslationOverflow);
        else ContentOffset = Math.Clamp(ContentOffset - step, 0, ContentOverflow);
        if (content != ContentOffset || translation != TranslationOffset)
        {
            LayoutPanel(Panel); InvalidateRect(Hwnd, 0, false);
        }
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
    partial void SelectionClick(Point screen, ref bool handled);
    partial void TranslationClick(Point local, ref bool handled);
    partial void PaintLookupBackdrop(nint dc);
    partial void PaintTranslation(nint dc);
    private partial int TranslationExtraHeight(int width);
    public void Dispose()
    {
        controller.Changed -= StateChanged;
        if (!thread.IsAlive) return;
        PostMessage(Hwnd, 0x0010, 0, 0);
        if (!thread.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("Overlay hooks did not shut down.");
    }
}
