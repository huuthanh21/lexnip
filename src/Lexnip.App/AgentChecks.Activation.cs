using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal static partial class AgentChecks
{
    internal static async Task<int> RunActivationOnlyAsync()
    {
        await RunActivationChecksAsync();
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "activation-checks.txt"),
            $"PASS {count} activation assertions\n" + string.Join("\n", assertions) + "\n");
        return 0;
    }

    static async Task RunActivationChecksAsync()
    {
        var monitor = MonitorBounds(new(0, 0));
        var direct = new Point(monitor.Left + 60, monitor.Top + 30);
        var away = new Point(monitor.Right - 30, monitor.Bottom - 30);
        var snapshot = new OcrSnapshot([new([new("detective", new(monitor.Left + 40, monitor.Top + 20,
            monitor.Left + 180, monitor.Top + 50))])], monitor.Width, monitor.Height, 0, 0, 0);
        var capture = new ActivationCapture();
        using var controller = new LookupController(capture, new TestProvider());
        using var overlay = new DefinitionOverlay(controller);
        overlay.Start(installHooks: false);
        var failures = new List<string>();
        int preparedPaints = 0;
        var paintedGenerations = new HashSet<long>();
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
                capture.Result.SetResult(snapshot);
                await WaitUntilAsync(() => !controller.State.IsLoading, TimeSpan.FromSeconds(5), "activation frame");
                overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
                Check(IsWindowVisible(overlay.Hwnd) && overlay.ViewState.Mode == mode,
                    $"{mode}/{refresh}: completed activation becomes visible in the requested mode");
                overlay.InvokeOnThread(() =>
                {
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
                });
            }
            controller.Dismiss();
            overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        }
        overlay.InvokeOnThread(() => overlay.BackgroundPainted = null);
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
    }

    sealed class ActivationCapture : IMonitorCapture
    {
        internal TaskCompletionSource<OcrSnapshot> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct) => Result.Task;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetLayeredWindowAttributes(nint hwnd, out uint key, out byte alpha, out uint flags);
}
