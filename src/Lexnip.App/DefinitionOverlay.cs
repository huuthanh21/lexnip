using System.Runtime.InteropServices;
using static Lexnip.OverlayPrototype.Native;
namespace Lexnip.App;

internal sealed partial class DefinitionOverlay : IDisposable
{
    internal const uint ActivateMessage = 0x8001, ClickMessage = 0x8002, DismissMessage = 0x8003;
    internal const uint StateMessage = 0x8004;
    const uint HideMessage = 0x8005, RestoreMessage = 0x8006;
    readonly LookupController controller;
    readonly Thread thread;
    readonly ManualResetEventSlim ready = new();
    readonly WindowProc proc;
    readonly HookProc mouse, keyboard;
    readonly AppInputRouter router = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<LookupState> updates = new();
    nint mouseHook, keyHook;
    internal nint Hwnd { get; private set; }
    internal bool HooksRemoved { get; private set; }
    internal LookupState ViewState = new(0, LookupMode.Closed);
    internal Rect Monitor, Panel, RetryBounds;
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
            SetWindowDisplayAffinity(Hwnd, 0x11);
            if (installInputHooks)
            {
                mouseHook = SetWindowsHookEx(14, mouse, instance, 0); Require(mouseHook != 0, "mouse hook");
                keyHook = SetWindowsHookEx(13, keyboard, instance, 0); Require(keyHook != 0, "keyboard hook");
            }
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
            AppEvidence.Write("overlay-cleanup", $"hooksRemoved={HooksRemoved}; windowExists={IsWindow(Hwnd)}");
        }
    }
    nint MouseHook(int code, nint wp, nint lp)
    {
        if (code < 0) return CallNextHookEx(mouseHook, code, wp, lp);
        var data = Marshal.PtrToStructure<MouseData>(lp);
        bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
        var route = router.Mouse((uint)wp, (int)(data.Data >> 16), Down(0x11), Down(0x12), Down(0x10), Down(0x5B) || Down(0x5C), data.Point);
        if (route.Activate)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(MonitorFromPoint(data.Point, 2), ref info)) router.Bounds = info.Monitor;
            PostMessage(Hwnd, ActivateMessage, data.Point.X, data.Point.Y);
        }
        else if (route.Click) PostMessage(Hwnd, ClickMessage, data.Point.X, data.Point.Y);
        return route.Consume ? 1 : CallNextHookEx(mouseHook, code, wp, lp);
    }
    nint KeyHook(int code, nint wp, nint lp)
    {
        if (code >= 0 && Marshal.PtrToStructure<KeyData>(lp).Vk == 0x1B)
        {
            bool active = router.Active;
            bool consume = router.Escape((uint)wp is 0x100 or 0x104, (uint)wp is 0x101 or 0x105);
            if (active && !router.Active) PostMessage(Hwnd, DismissMessage, 0, 0);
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
                case ActivateMessage:
                    Cursor = new((int)wp, (int)lp); Monitor = MonitorBounds(Cursor); router.Bounds = Monitor; router.Active = true;
                    SetWindowPos(hwnd, -1, Monitor.Left, Monitor.Top, Monitor.Width, Monitor.Height, 0x0010);
                    Scale = GetDpiForWindow(hwnd) / 96.0;
                    LayoutPanel(); _ = controller.ActivateAsync(Cursor); return 0;
                case ClickMessage: HandleClick(new((int)wp, (int)lp)); return 0;
                case DismissMessage: controller.Dismiss(); return 0;
                case StateMessage:
                    while (updates.TryDequeue(out var update)) ViewState = update;
                    if (scrollGeneration != ViewState.Generation) { ContentOffset = TranslationOffset = 0; scrollGeneration = ViewState.Generation; }
                    if (ViewState.IsOpen) LayoutPanel();
                    router.Active = ViewState.IsOpen;
                    ShowWindow(hwnd, router.Active && !captureHidden ? 8 : 0);
                    InvalidateRect(hwnd, 0, false); return 0;
                case HideMessage: captureHidden = true; ShowWindow(hwnd, 0); DwmFlush(); return 0;
                case RestoreMessage:
                    captureHidden = false;
                    var current = controller.State;
                    if (current.IsOpen && current.Generation == ViewState.Generation) ShowWindow(hwnd, 8);
                    return 0;
                case 0x000F: Paint(hwnd); return 0;
                case 0x0014: return 1;
                case 0x0021: return 3;
                case 0x0010: router.Active = false; DestroyWindow(hwnd); return 0;
                case 0x0002: PostQuitMessage(0); return 0;
            }
        }
        catch (Exception error) { controller.Dismiss(); ShowWindow(hwnd, 0); AppEvidence.Write("overlay-dispatch-failure", error.GetType().Name); }
        return DefWindowProc(hwnd, msg, wp, lp);
    }
    internal void HideForCapture() { if (IsWindow(Hwnd)) SendMessage(Hwnd, HideMessage, 0, 0); }
    internal void RestoreAfterCapture() { if (IsWindow(Hwnd)) SendMessage(Hwnd, RestoreMessage, 0, 0); }
    void LayoutPanel()
    {
        int width = Math.Min((int)(560 * Scale), Monitor.Width - 32), height = Math.Min((int)((660 + TranslationExtraHeight()) * Scale), Monitor.Height - 32);
        int left = Math.Clamp(Cursor.X - Monitor.Left + 24, 16, Monitor.Width - width - 16);
        int top = Math.Clamp(Cursor.Y - Monitor.Top + 24, 16, Monitor.Height - height - 16);
        Panel = new(left, top, left + width, top + height);
        RetryBounds = new(left + 16, Panel.Bottom - Math.Min((int)(58 * Scale), Panel.Height / 5), Math.Min(left + (int)(140 * Scale), left + Panel.Width / 2 - 8), Panel.Bottom - 16);
    }
    internal void HandleClick(Point screen)
    {
        var local = new Point(screen.X - Monitor.Left, screen.Y - Monitor.Top);
        bool handled = false;
        SelectionClick(screen, ref handled); if (handled) return;
        if (ScrollClick(local)) return;
        TranslationClick(local, ref handled); if (handled) return;
        if (ViewState.Error is not null && RetryBounds.Contains(local)) { _ = controller.RetryAsync(); return; }
        if (!Panel.Contains(local)) controller.Dismiss();
    }
    internal void Paint(nint hwnd)
    {
        var dc = BeginPaint(hwnd, out var ps);
        try
        {
            Fill(dc, new(0, 0, Monitor.Width, Monitor.Height), 0x00FF00FF);
            if (!ViewState.IsOpen) return;
            var font = CreateFont(-(int)Math.Round(18 * Scale), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 4, 0, "Segoe UI");
            var old = SelectObject(dc, font);
            try
            {
                SetBkMode(dc, 1); SetTextColor(dc, 0x00F2F3F5);
                PaintSelection(dc);
                if (ViewState.Mode == LookupMode.Selection && ViewState.Context is null && ViewState.Error is null) return;
                string text = ViewState.Context is null ? (ViewState.IsLoading ? "Recognizing text…" : "No word under cursor. Activate over an English word.") :
                    (ViewState.Definition is null ? ViewState.Context.Word + "\n\n" + (ViewState.Meaning.Length > 0 ? ViewState.Meaning : "Finding contextual meaning…") : DefinitionText(ViewState.Definition));
                if (ViewState.IsLoading) text += "\n\nLoading…";
                if (ViewState.Context is not null) text += "\n\nSource\n" + ViewState.Context.Sentence;
                if (ViewState.Error is not null) text += "\n\n" + ViewState.Error;
                var content = Panel; content.Bottom = TranslationContentBottom(RetryBounds.Top - 12);
                Fill(dc, Panel, 0x00302016);
                ScrollBox(dc, content, text, 0x00302016, false);
                if (ViewState.Error is not null) Box(dc, RetryBounds, "Retry", 0x00624B2E);
                else Box(dc, RetryBounds, "Esc to close", 0x00302016);
                PaintTranslation(dc);
            }
            finally { SelectObject(dc, old); DeleteObject(font); }
        }
        finally { EndPaint(hwnd, ref ps); }
    }
    internal static void Fill(nint dc, Rect rect, uint color)
    { var brush = CreateSolidBrush(color); try { FillRect(dc, ref rect, brush); } finally { DeleteObject(brush); } }
    internal static void Box(nint dc, Rect rect, string text, uint color)
    { Fill(dc, rect, color); rect.Left += 16; rect.Top += 12; rect.Right -= 16; DrawText(dc, text, text.Length, ref rect, 0x0010 | 0x0800); }
    void ScrollBox(nint dc, Rect area, string text, uint color, bool translation)
    {
        Fill(dc, area, color);
        int controls = (int)(52 * Scale), pad = (int)(12 * Scale);
        var viewport = new Rect(area.Left + pad, area.Top + pad, area.Right - controls - pad, area.Bottom - pad);
        var measured = new Rect(0, 0, viewport.Width, 0);
        DrawText(dc, text, text.Length, ref measured, 0x10 | 0x400);
        int overflow = Math.Max(0, measured.Height - viewport.Height);
        int offset = Math.Clamp(translation ? TranslationOffset : ContentOffset, 0, overflow);
        var up = new Rect(area.Right - controls, area.Top + pad, area.Right - pad, area.Top + pad + (int)(36 * Scale));
        var down = new Rect(up.Left, area.Bottom - pad - (int)(36 * Scale), up.Right, area.Bottom - pad);
        if (translation) { TranslationOffset = offset; TranslationOverflow = overflow; TranslationUpBounds = up; TranslationDownBounds = down; }
        else { ContentOffset = offset; ContentOverflow = overflow; ContentUpBounds = up; ContentDownBounds = down; }
        int saved = SaveDC(dc);
        try
        {
            IntersectClipRect(dc, viewport.Left, viewport.Top, viewport.Right, viewport.Bottom);
            var draw = new Rect(viewport.Left, viewport.Top - offset, viewport.Right, viewport.Top - offset + measured.Height);
            DrawText(dc, text, text.Length, ref draw, 0x10 | 0x800);
        }
        finally { RestoreDC(dc, saved); }
        if (overflow > 0)
        {
            Fill(dc, up, 0x00624B2E); Fill(dc, down, 0x00624B2E);
            DrawText(dc, "↑", 1, ref up, 0x1 | 0x4 | 0x20);
            DrawText(dc, "↓", 1, ref down, 0x1 | 0x4 | 0x20);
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
    [DllImport("gdi32.dll")] static extern int SaveDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool RestoreDC(nint dc, int saved);
    [DllImport("gdi32.dll")] static extern int IntersectClipRect(nint dc, int left, int top, int right, int bottom);
    internal static string DefinitionText(Lexnip.Connection.WordDefinition definition)
    {
        var details = new List<string> { definition.PartOfSpeech };
        if (definition.Ipa is not null) details.Add("/" + definition.Ipa.Trim('/') + "/");
        if (definition.CefrLevel is not null) details.Add(definition.CefrLevel);
        details.AddRange(definition.UsageLabels);
        return definition.Word + "\n" + string.Join(" · ", details) + "\n\n" + definition.Definition +
            (definition.Synonyms.Length > 0 ? "\n\nSynonyms: " + string.Join(", ", definition.Synonyms) : "");
    }
    // Feature adapters in separate files keep ticket 05/06 changes independent.
    partial void InitializeSelection();
    partial void InitializeTranslation();
    partial void SelectionClick(Point screen, ref bool handled);
    partial void TranslationClick(Point local, ref bool handled);
    partial void PaintSelection(nint dc);
    partial void PaintTranslation(nint dc);
    private partial int TranslationExtraHeight();
    private partial int TranslationContentBottom(int fallback);
    public void Dispose()
    {
        controller.Changed -= StateChanged;
        if (!thread.IsAlive) return;
        PostMessage(Hwnd, 0x0010, 0, 0);
        if (!thread.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("Overlay hooks did not shut down.");
    }
}
