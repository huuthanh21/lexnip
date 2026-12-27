using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal static partial class AgentChecks
{
    internal static async Task<int> RunActivationOnlyAsync()
    {
        var hasInputDesktop = GetCursorPos(out _);
        await RunActivationChecksAsync();
        if (hasInputDesktop) RunGameFreezeWorkerChecks();
        else assertions.Add("SKIP game freeze foreground-window worker checks (hidden desktop)");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "activation-checks.txt"),
            $"PASS {count} activation assertions\n" + string.Join("\n", assertions) + "\n");
        return 0;
    }

    static async Task RunActivationChecksAsync()
    {
        var hasCursor = GetCursorPos(out var direct);
        var monitor = MonitorBounds(hasCursor ? direct : new Point(0, 0));
        if (!hasCursor) direct = new Point(monitor.Left + monitor.Width / 2, monitor.Top + monitor.Height / 2);
        var away = new Point(direct.X < monitor.Left + monitor.Width / 2 ? monitor.Right - 30 : monitor.Left + 30,
            direct.Y < monitor.Top + monitor.Height / 2 ? monitor.Bottom - 30 : monitor.Top + 30);
        // Keep the real cursor still over the fixture word: direct reveal needs
        // an arrow, while selection reveal needs a hand without a mouse event.
        var snapshot = new OcrSnapshot([new([new("detective", new(direct.X - 20, direct.Y - 10,
            direct.X + 120, direct.Y + 20))])], monitor.Width, monitor.Height, 0, 0, 0);
        var capture = new ActivationCapture();
        using var controller = new LookupController(capture, new TestProvider());
        nint simulatedForeground = 0;
        var freeze = new ActivationFreeze();
        using var overlay = new DefinitionOverlay(controller)
        {
            FreezeForeground = () => simulatedForeground,
            StartGameFreeze = freeze.Start,
            CursorPosition = hasCursor ? null : () => direct
        };
        overlay.Start(installHooks: false);
        var failures = new List<string>();
        int preparedPaints = 0;
        var paintedGenerations = new HashSet<long>();
        LiveFixture? sourceWindow = null;
        nint coveringWindow = 0;
        overlay.InvokeOnThread(() =>
        {
            sourceWindow = new LiveFixture(monitor);
            coveringWindow = CreateWindowEx(0x08000080, "LexnipLiveFixture", "Lexnip screenshot input fixture", 0x80000000,
                monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0, 0, GetModuleHandle(null), 0);
            Require(coveringWindow != 0, "screenshot input fixture");
        });
        overlay.InvokeOnThread(() => overlay.BackgroundPainted = presented =>
        {
            if (overlay.ViewState.Snapshot is null || !paintedGenerations.Add(overlay.ViewState.Generation)) return;
            if (!GetLayeredWindowAttributes(overlay.Hwnd, out _, out var alpha, out var flags) ||
                (flags & 2) == 0 || alpha != 0)
                failures.Add("first activation paint exposed an unfinished surface");
            preparedPaints++;
        });
        foreach (var mode in new[] { LookupMode.Direct, LookupMode.Selection })
        {
            // First activation, then refresh with an existing frame still in the HWND.
            for (int refresh = 0; refresh < 2; refresh++)
            {
                capture.Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
                var point = mode == LookupMode.Direct ? direct : away;
                SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, point.X, point.Y);
                overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
                if (IsWindowVisible(overlay.Hwnd)) failures.Add($"{mode}/{refresh}: overlay shown before capture");
                overlay.HideForCapture();
                overlay.RestoreAfterCapture();
                if (IsWindowVisible(overlay.Hwnd)) failures.Add($"{mode}/{refresh}: overlay restored before OCR frame");
                // Activation can inherit a busy cursor from the underlying app.
                // Do not send mouse movement/WM_SETCURSOR before checking the reveal.
                overlay.InvokeOnThread(() => SetCursor(LoadCursor(0, refresh == 0 ? 32514 : 32650)));
                capture.Result.SetResult(snapshot);
                await WaitUntilAsync(() => !controller.State.IsLoading, TimeSpan.FromSeconds(5), "activation frame");
                overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
                Check(IsWindowVisible(overlay.Hwnd) && overlay.ViewState.Mode == mode &&
                    overlay.ViewState.SourceApplication is { WindowTitle: "Lexnip own-process live fixture" } source &&
                    source.Executable == Path.GetFileName(Environment.ProcessPath),
                    $"{mode}/{refresh}: activation presents the requested mode with the captured window's executable basename and title");
                Check(GetWindowDisplayAffinity(overlay.Hwnd, out var affinity) && affinity == 0,
                    $"{mode}/{refresh}: visible overlay allows Windows screenshots");
                overlay.InvokeOnThread(() =>
                {
                    Check(GetCursor() == LoadCursor(0, mode == LookupMode.Selection ? 32649 : 32512),
                        $"{mode}/{refresh}: revealing an activation replaces an inherited busy cursor without mouse movement");
                    var dc = GetDC(overlay.Hwnd);
                    var sample = mode == LookupMode.Direct ? new Point(overlay.Panel.Left + 12, overlay.Panel.Top + 16) :
                        new Point(monitor.Width - 10, monitor.Height - 10);
                    try
                    {
                        uint color = GetPixel(dc, sample.X, sample.Y);
                        Check(color != 0x00FF00FF && color != 0xFFFFFFFF &&
                            GetLayeredWindowAttributes(overlay.Hwnd, out _, out var alpha, out var flags) && ((flags & 2) == 0 || alpha == 255),
                            $"{mode}/{refresh}: reveal contains the finished frame at full opacity");
                    }
                    finally { ReleaseDC(overlay.Hwnd, dc); }
                    if (refresh == 0)
                    {
                        var state = controller.State;
                        var input = System.Runtime.InteropServices.Marshal.AllocHGlobal(64);
                        try
                        {
                            System.Runtime.InteropServices.Marshal.StructureToPtr(new MouseData { Point = direct }, input, false);
                            ShowWindow(overlay.Hwnd, 0);
                            Check(WindowFromPoint(direct) == sourceWindow!.Hwnd && overlay.MouseHook(0, 0x201, input) == 1,
                                $"{mode}: the captured source window cannot receive a left press");
                            ShowWindow(overlay.Hwnd, 8);
                            ShowWindow(coveringWindow, 8);
                            Require(SetWindowPos(coveringWindow, -1, monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0x0050), "cover overlay for input check");
                            Check(overlay.MouseHook(0, 0x202, input) == 1,
                                $"{mode}: an intercepted source press keeps its release balanced when another app opens");
                            Check(overlay.MouseHook(0, 0x201, input) == 0 && overlay.MouseHook(0, 0x202, input) == 0,
                                $"{mode}: a window above Lexnip receives both ends of a screenshot drag");
                            var passedPress = overlay.MouseHook(0, 0x201, input);
                            ShowWindow(coveringWindow, 0);
                            Check(passedPress == 0 && overlay.MouseHook(0, 0x202, input) == 0,
                                $"{mode}: a passed press keeps its release passed when the other window closes");
                            Require(SetWindowPos(coveringWindow, -1, monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0x0050), "restore screenshot input fixture");
                            if (mode == LookupMode.Direct)
                            {
                                SetWindowPos(coveringWindow, overlay.Hwnd, monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0x0010);
                                System.Runtime.InteropServices.Marshal.StructureToPtr(new MouseData { Point = away }, input, false);
                                Check(WindowFromPoint(away) == coveringWindow && overlay.MouseHook(0, 0x201, input) == 0 && overlay.MouseHook(0, 0x202, input) == 0,
                                    "direct lookup blocks its source window without blocking an unrelated app under the transparent overlay");
                                Require(SetWindowPos(coveringWindow, -1, monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0x0050), "cover overlay for Escape check");
                            }
                            System.Runtime.InteropServices.Marshal.StructureToPtr(new KeyData { Vk = 0x1B }, input, false);
                            Check(overlay.KeyHook(0, 0x100, input) == 0 && overlay.KeyHook(0, 0x101, input) == 0,
                                $"{mode}: Escape reaches a window above Lexnip");
                            Check(controller.State == state && IsWindowVisible(overlay.Hwnd),
                                $"{mode}: screenshot input leaves the lookup visible and unchanged");
                        }
                        finally
                        {
                            System.Runtime.InteropServices.Marshal.FreeHGlobal(input);
                            ShowWindow(coveringWindow, 0);
                        }
                        input = System.Runtime.InteropServices.Marshal.AllocHGlobal(64);
                        try
                        {
                            var click = mode == LookupMode.Direct ? new Point(monitor.Left + overlay.Panel.Left + 12, monitor.Top + overlay.Panel.Top + 60) : away;
                            System.Runtime.InteropServices.Marshal.StructureToPtr(new MouseData { Point = click }, input, false);
                            Check(overlay.MouseHook(0, 0x201, input) == 1 && overlay.MouseHook(0, 0x202, input) == 1,
                                $"{mode}: Lexnip input resumes when the other window closes");
                        }
                        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(input); }
                    }
                });
            }
            controller.Dismiss();
            overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        }
        overlay.InvokeOnThread(() => overlay.BackgroundPainted = null);
        Check(capture.FrameCaptured is null && freeze.Starts == 0, "mouse lookup does not request suspension by default");
        simulatedForeground = sourceWindow!.Hwnd;
        overlay.SetFreezeGameDuringLookup(true);

        capture.Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, direct.X, direct.Y);
        var onFrameCaptured = capture.FrameCaptured;
        Check(onFrameCaptured is not null && freeze.Starts == 0, "opted-in mouse lookup waits for raw capture before requesting suspension");
        onFrameCaptured!();
        var target = await freeze.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(target == (simulatedForeground, simulatedForeground), "mouse lookup suspends only the captured foreground window");
        capture.Result.SetResult(snapshot);
        await WaitUntilAsync(() => !controller.State.IsLoading, TimeSpan.FromSeconds(5), "frozen lookup frame");
        overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        Check(!IsWindowVisible(overlay.Hwnd), "lookup stays hidden while the suspension outcome is pending");
        freeze.Settled = true;
        await WaitUntilAsync(() => IsWindowVisible(overlay.Hwnd), TimeSpan.FromSeconds(5), "frozen lookup reveal");
        SendMessage(overlay.Hwnd, DefinitionOverlay.DismissMessage, 0, 0);
        await freeze.Released.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!controller.State.IsOpen, "mouse dismissal releases the freeze lease");

        capture.Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, direct.X, direct.Y);
        onFrameCaptured = capture.FrameCaptured;
        SendMessage(overlay.Hwnd, DefinitionOverlay.DismissMessage, 0, 0);
        onFrameCaptured!();
        capture.Result.SetResult(snapshot);
        overlay.InvokeOnThread(() => Check(freeze.Starts == 1, "late raw capture cannot freeze after dismissal"));
        overlay.SetFreezeGameDuringLookup(false);
        overlay.InvokeOnThread(() => { DestroyWindow(coveringWindow); sourceWindow!.Dispose(); });
        Check(preparedPaints >= 4, "each activation paints its first frame before revealing it");
        Check(failures.Count == 0, "activation never presents an empty or stale frame during capture/OCR: " + string.Join("; ", failures));

        capture.Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, direct.X, direct.Y);
        controller.Dismiss();
        overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        overlay.HideForCapture(); overlay.RestoreAfterCapture(); capture.Result.SetResult(snapshot);
        overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        Check(!IsWindowVisible(overlay.Hwnd) && !controller.State.IsOpen, "dismissal during capture cannot reveal a stale activation frame");

        capture.Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, direct.X, direct.Y);
        capture.Result.SetException(new InvalidOperationException("Synthetic capture failure"));
        await WaitUntilAsync(() => controller.State.Error is not null, TimeSpan.FromSeconds(5), "capture error frame");
        overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        Check(IsWindowVisible(overlay.Hwnd) && overlay.ViewState.Error is not null && overlay.Panel.Width > 0,
            "capture failure still presents useful Retry guidance without an OCR snapshot");

        overlay.InvokeOnThread(() =>
        {
            nint tempForeground = 0;
            try
            {
                var foregroundBefore = GetForegroundWindow();
                var source = foregroundBefore;
                if (source == 0)
                {
                    tempForeground = CreateWindowEx(0, "Static", "Lexnip foreground fixture", 0x00CF0000,
                        100, 100, 300, 200, 0, 0, 0, 0);
                    source = tempForeground;
                }
                Require(source != 0, "gamepad capture failure fixture foreground window");
                overlay.BeginGamepadLookup(source, 0);
                Require(controller.State.Error is not null, "gamepad capture failure before freeze");
                SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
                Check(!controller.State.IsOpen && !IsWindowVisible(overlay.Hwnd) && GetForegroundWindow() == foregroundBefore,
                    "gamepad capture failure before the freeze dismisses without requesting focus or revealing Retry");
            }
            finally { if (tempForeground != 0) DestroyWindow(tempForeground); }
        });
    }

    sealed class ActivationCapture : IMonitorCapture
    {
        internal TaskCompletionSource<OcrSnapshot> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Action? FrameCaptured;
        public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct) => Result.Task;
        public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct, Action? onFrameCaptured)
        {
            FrameCaptured = onFrameCaptured;
            return Result.Task;
        }
    }

    sealed class ActivationFreeze : IGameFreeze
    {
        internal int Starts;
        internal volatile bool Settled;
        internal readonly TaskCompletionSource<(nint, nint)> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool IsSettled => Settled;
        public bool IsReleased => Released.Task.IsCompleted;
        public void Dispose() => Released.TrySetResult();
        internal IGameFreeze Start(nint source, nint foreground)
        {
            Starts++;
            Started.TrySetResult((source, foreground));
            return this;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetLayeredWindowAttributes(nint hwnd, out uint key, out byte alpha, out uint flags);
}
