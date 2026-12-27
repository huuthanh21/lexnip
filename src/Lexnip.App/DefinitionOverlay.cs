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
    internal const uint PressMessage = 0x800A, ReleaseMessage = 0x800B;
    const uint CancelPressMessage = 0x800C;
    bool panelPressed;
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
    internal Rect MeaningTabBounds => TabBounds(DefinitionTab.Meaning);
    internal Rect UsageTabBounds => TabBounds(DefinitionTab.Usage);
    internal Rect ContextTabBounds => TabBounds(DefinitionTab.Context);
    internal Rect WordTranslationBounds => Layout.Content?.WordTranslation ?? default;
    internal DefinitionTab ActiveTab = DefinitionTab.Meaning;
    internal bool WordTranslationExpanded;
    const nuint LoadingTimer = 42, GamepadTimer = 43;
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
    internal int ContentOverflow => Layout.Content?.Overflow ?? 0;
    internal int ContentOffset;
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
            ContentOffset = 0;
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
        else if (route.Consume && (uint)wp == 0x201)
            PostMessage(Hwnd, PressMessage, data.Point.X, data.Point.Y);
        else if (route.Click)
            PostMessage(Hwnd, ReleaseMessage, data.Point.X, data.Point.Y);
        else if (routingEnabled && route.Consume && (uint)wp == 0x202)
            PostMessage(Hwnd, CancelPressMessage, 0, 0);
        return route.Consume ? 1 : CallNextHookEx(mouseHook, code, wp, lp);
    }
    internal Func<Point?>? CursorPosition;
    bool TryGetCursorPos(out Point cursor)
    {
        if (CursorPosition is not null)
        {
            var value = CursorPosition();
            cursor = value ?? default;
            return value.HasValue;
        }
        return GetCursorPos(out cursor);
    }
    internal nint KeyHook(int code, nint wp, nint lp)
    {
        if (code >= 0 && Marshal.PtrToStructure<KeyData>(lp).Vk == 0x1B)
        {
            bool active = router.Active;
            bool inputAvailable = GamepadOwnsFocus() ||
                (!freezeEnding && gameFreeze is { IsReleased: false } && GetForegroundWindow() == sourceWindow) ||
                !TryGetCursorPos(out var cursor) || OwnsInput(cursor);
            bool consume = router.Escape((uint)wp is 0x100 or 0x104, (uint)wp is 0x101 or 0x105, inputAvailable);
            if (active && !router.Active)
            {
                if (CancelSelection()) router.Active = true;
                else PostMessage(Hwnd, DismissMessage, 0, 0);
            }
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
                case PressMessage:
                    if (gamepadPhase != GamepadPhase.Idle) return 0;
                    panelPressed = Panel.Contains(new((int)wp - Monitor.Left, (int)lp - Monitor.Top));
                    if (!panelPressed) BeginSelection(new((int)wp, (int)lp));
                    return 0;
                case CancelPressMessage:
                    if (gamepadPhase == GamepadPhase.Idle) CancelSelection();
                    panelPressed = false;
                    return 0;
                case ReleaseMessage:
                    if (gamepadPhase != GamepadPhase.Idle) return 0;
                    var release = new Point((int)wp, (int)lp);
                    if (gesture is not null) FinishSelection(release);
                    else if (ViewState.Mode != LookupMode.Selection ||
                        (panelPressed && Panel.Contains(new(release.X - Monitor.Left, release.Y - Monitor.Top))))
                        HandleClick(release);
                    panelPressed = false;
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
                        CancelSelection();
                        ContentOffset = 0;
                        ActiveTab = DefinitionTab.Meaning;
                        WordTranslationExpanded = false;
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
                        case LoadingTimer:
                            InvalidateRect(hwnd, 0, false); return 0;
                        case GamepadTimer:
                            TickGamepad(); return 0;
                        case GameFreezeTimer:
                            TickGameFreeze(); return 0;
                    }
                    break;
                case 0x0020: // WM_SETCURSOR, client area
                    if (((long)lp & 0xffff) == 1 && TryGetCursorPos(out var cursor))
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
                    ExtendSelection(new(hover.X + Monitor.Left, hover.Y + Monitor.Top));
                    if (IsWindowVisible(hwnd) && new Rect(0, 0, Monitor.Width, Monitor.Height).Contains(hover)) UpdateCursor(hover);
                    if (previousControl != HoverControl(hover) || !ReferenceEquals(previousWord, HoveredWord(hover))) InvalidateRect(hwnd, 0, false);
                    return 0;
                case 0x020A:
                    if (gamepadPhase == GamepadPhase.Idle && gesture is null)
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
        CancelSelection();
        panelPressed = false;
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
        if (gamepadPhase == GamepadPhase.Idle && TryGetCursorPos(out var cursor) && Monitor.Contains(cursor))
            UpdateCursor(new(cursor.X - Monitor.Left, cursor.Y - Monitor.Top));
    }
    Rect TabBounds(DefinitionTab tab)
    {
        if (Layout.Tabs is not { } tabs) return default;
        foreach (var item in tabs) if (item.Tab == tab) return item.Bounds;
        return default;
    }
    bool HasUsageContent => ViewState.Definition is { } d && (d.UsageNote is not null || d.Examples is { Length: > 0 });
    DefinitionTab EffectiveTab() => ActiveTab == DefinitionTab.Usage && !HasUsageContent ? DefinitionTab.Meaning : ActiveTab;
    int HoverControl(Point point)
    {
        if (Layout.Tabs is { } tabs)
        {
            for (int i = 0; i < tabs.Length; i++)
                if (tabs[i].Bounds.Contains(point)) return 20 + i;
        }
        if (WordTranslationBounds.Contains(point)) return 10;
        if (ViewState.Error is not null && RetryBounds.Contains(point)) return 3;
        if (ViewState.Context is not null && TranslationBounds.Contains(point)) return 4;
        if (ViewState.TranslationError is not null && TranslationRetryBounds.Contains(point)) return 5;
        if (ContentOverflow > 0 && ContentUpBounds.Contains(point)) return 6;
        if (ContentOverflow > 0 && ContentDownBounds.Contains(point)) return 7;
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
        if (Layout.Tabs is { } tabs)
        {
            foreach (var item in tabs)
            {
                if (item.Bounds.Contains(local))
                {
                    if (ActiveTab != item.Tab)
                    {
                        ActiveTab = item.Tab;
                        ContentOffset = 0;
                        LayoutPanel();
                        InvalidateRect(Hwnd, 0, false);
                    }
                    return;
                }
            }
        }
        if (WordTranslationBounds.Contains(local))
        {
            WordTranslationExpanded = !WordTranslationExpanded;
            LayoutPanel(); InvalidateRect(Hwnd, 0, false); return;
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
        if (hideDefinition || Panel.Width <= 0) return;
        int radius = Px(10);
        Rounded(dc, Panel, palette.Surface, palette.Stroke, radius);
        if (IsDefinitionLoading)
        {
            PaintDefinitionSkeleton(dc);
            return;
        }
        Text(dc, Layout.Header!.Title, DefinitionTitle(ViewState), 23, 600, palette.Text);
        PaintHeader(dc, Layout.Header!);
        PaintTabs(dc, Layout.Tabs!);
        ScrollRuns(dc, Layout.Content!);
        PaintMeaningFooter(dc, radius);
        if (HasRetryFooter)
        {
            var separator = new Rect(Panel.Left + 1, RetryBounds.Top - Px(10), Panel.Right - 1, RetryBounds.Top - Px(10) + 1);
            Fill(dc, separator, palette.Divider);
        }
        if (ViewState.Error is not null) ButtonBox(dc, RetryBounds, "Retry definition", true);
        if (ViewState.TranslationError is not null) ButtonBox(dc, TranslationRetryBounds, "Retry translation", true);
    }
    void PaintMeaningFooter(nint dc, int panelRadius)
    {
        if (Layout.Footer.Height <= 0 || Layout.Translation.Width <= 0) return;
        int saved = SaveDC(dc);
        nint region = 0;
        try
        {
            int innerRadius = Math.Max(0, panelRadius * 2 - 2);
            region = CreateRoundRectRgn(Panel.Left + 1, Panel.Top + 1, Panel.Right - 1, Panel.Bottom - 1, innerRadius, innerRadius);
            SelectClipRgn(dc, region);
            Fill(dc, Layout.Footer, palette.SubtleSurface);
            Fill(dc, new(Layout.Footer.Left, Layout.Footer.Top, Layout.Footer.Right, Layout.Footer.Top + 1), palette.Divider);
            var area = Layout.Translation;
            if (area.Contains(hover))
                textRenderer.Rounded(dc, area, palette.AccentSoft,
                    palette.HighContrastMode ? palette.Stroke : null, (float)(6 * Scale));
            else if (palette.HighContrastMode)
                textRenderer.Rounded(dc, area, palette.SubtleSurface, palette.Stroke, (float)(6 * Scale));
            var icon = new Rect(area.Left + Px(8), area.Top, area.Left + Px(24), area.Bottom);
            textRenderer.Draw(dc, icon, "\uE794", (float)(14 * Scale), 400, palette.Accent, 0x1 | 0x4 | 0x20, symbol: true);
            var label = new Rect(area.Left + Px(28), area.Top, area.Right - Px(8), area.Bottom);
            Text(dc, label, MeaningFooterLabel(), 13, 600, palette.Accent, 0x4 | 0x20);
        }
        finally
        {
            RestoreDC(dc, saved);
            if (region != 0) DeleteObject(region);
        }
    }
    [DllImport("gdi32.dll", SetLastError = true)] static extern nint CreateCompatibleBitmap(nint dc, int width, int height);
    [DllImport("gdi32.dll", SetLastError = true)] static extern bool BitBlt(nint dest, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);
    [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);
    [DllImport("gdi32.dll")] static extern int SelectClipRgn(nint dc, nint hrgn);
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
        else Text(dc, area, label, 13.5, 600, accent ? palette.OnAccent : palette.Text, 0x1 | 0x4 | 0x20);
    }

    internal enum RunKind { Text, Synonyms, TranslationPeek, UsageNote, ContextQuote, TranslateAction, TranslationCard }
    internal sealed record TextRun(string Value, double Size, int Weight, uint Color, double Gap = 10,
        RunKind Kind = RunKind.Text, string[]? Chips = null, Lexnip.Connection.TranslationHighlight? Highlight = null,
        TextRange[]? BoldRanges = null, bool Bullet = false, bool Italic = false);

    List<TextRun> ActiveTabRuns() => EffectiveTab() switch
    {
        DefinitionTab.Usage => UsageRuns(),
        DefinitionTab.Context => ContextRuns(),
        _ => MeaningRuns()
    };

    List<TextRun> MeaningRuns()
    {
        var runs = new List<TextRun>();
        if (ViewState.Context is null)
            runs.Add(new(ViewState.IsLoading ? "Recognizing text…" : "No word found. Point at an English word and try again.", 15.5, 400, palette.Text));
        else if (ViewState.Definition is { } definition)
        {
            runs.Add(new(definition.Definition, 15.5, 400, palette.Text, 12));
            if (definition.Synonyms is { Length: > 0 } synonyms)
                runs.Add(new("", 12.5, 400, palette.Secondary, 14, RunKind.Synonyms, Chips: synonyms));
            string peekText = WordTranslationExpanded
                ? (definition.WordTranslation ?? $"{ViewState.TranslationLanguage.EnglishName} meaning unavailable")
                : $"Reveal {ViewState.TranslationLanguage.EnglishName} meaning";
            runs.Add(new(peekText, WordTranslationExpanded ? 14.5 : 13.5, 400,
                WordTranslationExpanded ? palette.Text : palette.Secondary, 0, RunKind.TranslationPeek));
        }
        if (ViewState.Error is not null) runs.Add(new(ViewState.Error, 14, 400, palette.Error, 0));
        return runs;
    }

    List<TextRun> UsageRuns()
    {
        var runs = new List<TextRun>();
        if (ViewState.Definition is not { } definition) return runs;
        if (definition.UsageNote is { } note)
            runs.Add(new(note, 14.5, 400, palette.Text, definition.Examples is { Length: > 0 } ? 16 : 0, RunKind.UsageNote));
        if (definition.Examples is { Length: > 0 } examples)
        {
            runs.Add(new("In sentences", 12, 600, palette.Tertiary, 7));
            var forms = new[] { definition.Headword, definition.Word }.Where(word => !string.IsNullOrWhiteSpace(word))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(word => word.Length).Select(Regex.Escape);
            var pattern = @"\b(?:" + string.Join("|", forms) + @")\b";
            for (int i = 0; i < examples.Length; i++)
            {
                var (example, bold) = FormatExample(examples[i], pattern);
                runs.Add(new(example, 14.5, 400, palette.Text, i + 1 < examples.Length ? 8 : 0, BoldRanges: bold, Bullet: true));
            }
        }
        return runs;
    }

    internal static (string Text, TextRange[] Bold) FormatExample(string example, string fallbackPattern)
    {
        var spans = new List<TextRange>();
        int start = -1, removed = 0;
        bool valid = true;
        string plain = Regex.Replace(example, @"</?b\s*>", match =>
        {
            int position = match.Index - removed;
            removed += match.Length;
            if (match.Value == "<b>" && start < 0) start = position;
            else if (match.Value == "</b>" && start >= 0 && position > start)
            {
                spans.Add(new((uint)start, (uint)(position - start)));
                start = -1;
            }
            else valid = false;
            return "";
        }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (valid && start < 0 && spans.Count > 0) return (plain, spans.ToArray());
        return (plain, Regex.Matches(plain, fallbackPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            .Select(match => new TextRange((uint)match.Index, (uint)match.Length)).ToArray());
    }

    List<TextRun> ContextRuns()
    {
        var runs = new List<TextRun>();
        if (ViewState.Context is null) return runs;
        runs.Add(new(ViewState.Context.Text, 14.5, 400, palette.Secondary, 14, RunKind.ContextQuote, Italic: true));
        if (!ViewState.IsTranslationLoading && ViewState.Translation is null && ViewState.TranslationError is null)
            runs.Add(new($"Translate to {ViewState.TranslationLanguage.EnglishName}", 13, 600, palette.Accent, 0, RunKind.TranslateAction));
        else
        {
            string body = ViewState.IsTranslationLoading ? "Translating…" : ViewState.TranslationError ?? ViewState.Translation!;
            uint color = ViewState.IsTranslationLoading ? palette.Tertiary : ViewState.TranslationError is not null ? palette.Error : palette.Text;
            var highlight = ViewState.IsTranslationLoading || ViewState.TranslationError is not null ? null : ViewState.TranslationHighlight;
            runs.Add(new(body, 14.5, 400, color, 0, RunKind.TranslationCard, Highlight: highlight, Italic: ViewState.IsTranslationLoading));
        }
        return runs;
    }

    int MeasureTabContentHeight(int width)
    {
        palette ??= OverlayPalette.SystemTheme();
        var runs = ActiveTabRuns();
        var heights = MeasureRuns(runs, Math.Max(1, width - Px(40)));
        return (int)Math.Ceiling(TotalHeight(runs, heights) / Scale);
    }

    List<int> MeasureRuns(List<TextRun> runs, int width)
    {
        var heights = new List<int>();
        foreach (var run in runs)
        {
            int height = run.Kind switch
            {
                RunKind.Synonyms => MeasureSynonyms(run.Chips!, width),
                RunKind.TranslationPeek => MeasureTranslationPeek(run, width),
                RunKind.UsageNote => textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight, Math.Max(1, width - Px(13))),
                RunKind.ContextQuote => textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight, Math.Max(1, width - Px(12)), italic: true),
                RunKind.TranslateAction => Math.Max(Px(34), textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight, Math.Max(1, width - Px(40))) + Px(12)),
                RunKind.TranslationCard => MeasureTranslationCard(run, width),
                _ => textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight, Math.Max(1, width - BulletIndent(run)), run.Italic, run.BoldRanges)
            };
            heights.Add(height);
        }
        return heights;
    }

    int MeasureSynonyms(string[] chips, int width)
    {
        int x = textRenderer.Width("Similar", (float)(12.5 * Scale), 400) + Px(8);
        int y = 0, rowHeight = Px(22), gapX = Px(6), gapY = Px(6);
        foreach (var chip in chips)
        {
            int chipW = Math.Min(width, textRenderer.Width(chip, (float)(12.5 * Scale), 400) + Px(18));
            if (x > 0 && x + chipW > width) { x = 0; y += rowHeight + gapY; }
            x += chipW + gapX;
        }
        return y + rowHeight;
    }

    int MeasureTranslationPeek(TextRun run, int width)
    {
        int badgeW = textRenderer.Width(LanguageBadge, (float)(11 * Scale), 600) + Px(12);
        string hint = WordTranslationExpanded ? "Hide" : "Click to peek";
        int hintW = textRenderer.Width(hint, (float)(11.5 * Scale), 400);
        int textWidth = Math.Max(1, width - Px(24) - badgeW - Px(10) - hintW - Px(10));
        int textHeight = textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight, textWidth);
        return Math.Max(Px(38), textHeight + Px(16));
    }

    int MeasureTranslationCard(TextRun run, int width)
    {
        int innerWidth = Math.Max(1, width - Px(26));
        int labelHeight = textRenderer.Measure("Context translation", (float)(11.5 * Scale), 400, innerWidth);
        int bodyHeight = textRenderer.Measure(run.Value, (float)(run.Size * Scale), run.Weight, innerWidth, run.Italic);
        return Px(22) + labelHeight + Px(4) + bodyHeight;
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
                switch (run.Kind)
                {
                    case RunKind.Synonyms:
                        PaintSynonyms(dc, bounds, run.Chips!);
                        break;
                    case RunKind.TranslationPeek:
                        PaintTranslationPeek(dc, bounds, run);
                        break;
                    case RunKind.UsageNote:
                        textRenderer.Rounded(dc, new(bounds.Left, bounds.Top + Px(2), bounds.Left + Px(3), bounds.Bottom - Px(2)),
                            palette.Accent, null, (float)(1.5 * Scale));
                        Text(dc, new(bounds.Left + Px(13), bounds.Top, bounds.Right, bounds.Bottom), run.Value, run.Size, run.Weight, run.Color);
                        break;
                    case RunKind.ContextQuote:
                        if (ViewState.Context is { } context)
                        {
                            textRenderer.Rounded(dc, new(bounds.Left, bounds.Top + Px(2), bounds.Left + Px(2), bounds.Bottom - Px(2)),
                                palette.Stroke, null, (float)(1 * Scale));
                            textRenderer.Draw(dc, new(bounds.Left + Px(12), bounds.Top, bounds.Right, bounds.Bottom), run.Value,
                                (float)(run.Size * Scale), run.Weight, run.Color, 0x10, highlightStart: context.TargetStart,
                                highlightWord: context.Word, italic: true);
                        }
                        break;
                    case RunKind.TranslateAction:
                        PaintTranslateAction(dc, bounds, run.Value);
                        break;
                    case RunKind.TranslationCard:
                        PaintTranslationCard(dc, bounds, run);
                        break;
                    default:
                        if (run.Bullet)
                            Text(dc, new(bounds.Left - BulletIndent(run), bounds.Top, bounds.Left, bounds.Bottom),
                                "•", run.Size, run.Weight, palette.Tertiary, 0x20);
                        textRenderer.Draw(dc, bounds, run.Value,
                            (float)(run.Size * Scale), run.Weight, run.Color, 0x10,
                            italic: run.Italic, boldRanges: run.BoldRanges);
                        break;
                }
            }
        }
        finally { RestoreDC(dc, saved); }
        if (layout.Overflow > 0)
        {
            ButtonBox(dc, layout.Up, "\uE70E", false, true); ButtonBox(dc, layout.Down, "\uE70D", false, true);
        }
    }

    void PaintSynonyms(nint dc, Rect bounds, string[] chips)
    {
        int rowHeight = Px(22), gapX = Px(6), gapY = Px(6);
        int labelW = textRenderer.Width("Similar", (float)(12.5 * Scale), 400);
        Text(dc, new(bounds.Left, bounds.Top, bounds.Left + labelW, bounds.Top + rowHeight), "Similar", 12.5, 400, palette.Tertiary, 0x4 | 0x20);
        int x = bounds.Left + labelW + Px(8), y = bounds.Top;
        foreach (var chip in chips)
        {
            int chipW = Math.Min(bounds.Width, textRenderer.Width(chip, (float)(12.5 * Scale), 400) + Px(18));
            if (x > bounds.Left && x + chipW > bounds.Right) { x = bounds.Left; y += rowHeight + gapY; }
            var pill = new Rect(x, y, x + chipW, y + rowHeight);
            textRenderer.Rounded(dc, pill, palette.ChipFill,
                palette.HighContrastMode ? palette.Stroke : null, (float)(11 * Scale));
            Text(dc, pill, chip, 12.5, 400, palette.Secondary, 0x1 | 0x4 | 0x20);
            x += chipW + gapX;
        }
    }

    void PaintTranslationPeek(nint dc, Rect bounds, TextRun run)
    {
        bool hovered = bounds.Contains(hover);
        if (WordTranslationExpanded)
            textRenderer.Rounded(dc, bounds, palette.AccentSoft,
                palette.HighContrastMode ? palette.Stroke : null, (float)(7 * Scale));
        else
            textRenderer.Rounded(dc, bounds, hovered ? palette.VeilHover : palette.VeilFill,
                palette.VeilStroke, (float)(7 * Scale), dashed: true);

        int badgeW = textRenderer.Width(LanguageBadge, (float)(11 * Scale), 600) + Px(12);
        int badgeH = Px(19);
        int badgeTop = bounds.Top + Px(9);
        var badge = new Rect(bounds.Left + Px(12), badgeTop, bounds.Left + Px(12) + badgeW, badgeTop + badgeH);
        textRenderer.Rounded(dc, badge, WordTranslationExpanded ? palette.Accent : palette.Card,
            !WordTranslationExpanded && palette.HighContrastMode ? palette.Stroke : null, (float)(4 * Scale));
        Text(dc, badge, LanguageBadge, 11, 600, WordTranslationExpanded ? palette.OnAccent : palette.Secondary, 0x1 | 0x4 | 0x20);

        string hint = WordTranslationExpanded ? "Hide" : "Click to peek";
        int hintW = textRenderer.Width(hint, (float)(11.5 * Scale), 400);
        var hintRect = new Rect(bounds.Right - Px(12) - hintW, bounds.Top + Px(8), bounds.Right - Px(12), bounds.Top + Px(8) + Px(20));
        Text(dc, hintRect, hint, 11.5, 400, palette.Tertiary, 0x4 | 0x20);

        var textRect = new Rect(badge.Right + Px(10), bounds.Top + Px(8), hintRect.Left - Px(10), bounds.Bottom - Px(8));
        uint textColor = WordTranslationExpanded ? palette.Text : hovered ? palette.Text : palette.Secondary;
        Text(dc, textRect, run.Value, run.Size, run.Weight, textColor, WordTranslationExpanded || bounds.Height > Px(39) ? 0x10u : (0x4u | 0x20u));
    }

    void PaintTranslateAction(nint dc, Rect bounds, string label)
    {
        bool hovered = bounds.Contains(hover);
        textRenderer.Rounded(dc, bounds, hovered ? palette.AccentSoftHover : palette.AccentSoft,
            palette.HighContrastMode ? palette.Stroke : null, (float)(6 * Scale));
        var icon = new Rect(bounds.Left + Px(10), bounds.Top, bounds.Left + Px(26), bounds.Bottom);
        textRenderer.Draw(dc, icon, "\uE794", (float)(14 * Scale), 400, palette.Accent, 0x1 | 0x4 | 0x20, symbol: true);
        Text(dc, new(bounds.Left + Px(30), bounds.Top + Px(6), bounds.Right - Px(10), bounds.Bottom - Px(6)), label, 13, 600, palette.Accent, 0x10);
    }

    void PaintTranslationCard(nint dc, Rect bounds, TextRun run)
    {
        textRenderer.Rounded(dc, bounds, palette.Card, palette.Divider, (float)(7 * Scale));
        int innerLeft = bounds.Left + Px(13), innerRight = bounds.Right - Px(13);
        int innerWidth = Math.Max(1, innerRight - innerLeft);
        int labelH = textRenderer.Measure("Context translation", (float)(11.5 * Scale), 400, innerWidth);
        Text(dc, new(innerLeft, bounds.Top + Px(11), innerRight, bounds.Top + Px(11) + labelH),
            "Context translation", 11.5, 400, palette.Tertiary);
        var bodyRect = new Rect(innerLeft, bounds.Top + Px(11) + labelH + Px(4), innerRight, bounds.Bottom - Px(11));
        textRenderer.Draw(dc, bodyRect, run.Value, (float)(run.Size * Scale), run.Weight, run.Color, 0x10,
            highlightStart: run.Highlight?.Start ?? -1, highlightWord: run.Highlight?.Text, italic: run.Italic);
    }

    bool ScrollClick(Point local)
    {
        int step = Math.Max(1, (int)(120 * Scale));
        if (ContentOverflow > 0 && ContentUpBounds.Contains(local)) ContentOffset = Math.Max(0, ContentOffset - step);
        else if (ContentOverflow > 0 && ContentDownBounds.Contains(local)) ContentOffset = Math.Min(ContentOverflow, ContentOffset + step);
        else return false;
        LayoutPanel(Panel); InvalidateRect(Hwnd, 0, false); return true;
    }
    void ScrollWheel(int delta, Point screen) => ScrollAt((int)Math.Round(delta / 120.0 * Px(72)),
        new(screen.X - Monitor.Left, screen.Y - Monitor.Top));
    void ScrollAt(int step, Point local)
    {
        if (!Panel.Contains(local)) return;
        int previous = ContentOffset;
        ContentOffset = Math.Clamp(ContentOffset - step, 0, ContentOverflow);
        if (previous != ContentOffset)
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
    public void Dispose()
    {
        controller.Changed -= StateChanged;
        if (!thread.IsAlive) return;
        PostMessage(Hwnd, 0x0010, 0, 0);
        if (!thread.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("Overlay hooks did not shut down.");
    }
}
