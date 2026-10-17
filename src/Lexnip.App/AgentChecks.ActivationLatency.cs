using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    // Own-process fixture, real shortcut routing/capture/OCR/first paint, no provider request.
    internal static int RunActivationLatency(string reportPath, bool warm)
    {
        try
        {
            GetCursorPos(out var cursor);
            var monitor = MonitorBounds(cursor);
            using var fixture = new LiveFixture(monitor)
                { OcrText = "Harbor lamps flickered in the rain.\nA weary detective watched the empty street." };
            fixture.ChangeColor(0x00FFFFFF);
            var capture = new DesktopCapture();
            using var controller = new LookupController(capture, new DelayedProvider());
            using var overlay = new DefinitionOverlay(controller);
            capture.Overlay = overlay;
            overlay.SetShortcut(new(Control: false));
            overlay.Start(installHooks: false);
            using var revealed = new ManualResetEventSlim();
            double elapsedMs = 0;
            var clock = new Stopwatch();
            overlay.FrameRevealed = () =>
            {
                DwmFlush();
                elapsedMs = clock.Elapsed.TotalMilliseconds;
                revealed.Set();
            };
            if (warm)
            {
                SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, monitor.Left + 180, monitor.Top + 105);
                if (!revealed.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException("Warm-up reveal timed out.");
                controller.Dismiss();
                capture.WaitForIdleAsync().GetAwaiter().GetResult();
                overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
                revealed.Reset();
            }
            var input = Marshal.AllocHGlobal(Marshal.SizeOf<MouseData>());
            try
            {
                // The middle of "detective" in the fixed 28px Segoe UI fixture.
                Marshal.StructureToPtr(new MouseData { Point = new(monitor.Left + 180, monitor.Top + 105), Data = 2u << 16 }, input, false);
                clock.Restart();
                Require(overlay.MouseHook(0, 0x20B, input) == 1, "benchmark shortcut press");
                Require(overlay.MouseHook(0, 0x20C, input) == 1, "benchmark shortcut release");
            }
            finally { Marshal.FreeHGlobal(input); }
            if (!revealed.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException("Definition reveal timed out.");
            var state = controller.State;
            if (state.Mode != LookupMode.Direct || state.Context?.Word != "detective" ||
                state.Context.Text != "Harbor lamps flickered in the rain. A weary detective watched the empty street." ||
                state.Error is not null || state.Definition is not null || capture.Count != (warm ? 2 : 1))
                throw new InvalidOperationException("Benchmark did not reveal the complete direct lookup before inference.");
            var snapshot = state.Snapshot!;
            var stages = snapshot.Stages!;
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { activationMs = elapsedMs, warm,
                monitor.Width, monitor.Height, snapshot.CaptureMs, snapshot.OcrMs,
                stages.ModelLoadMs, stages.PreparationMs, stages.DetectionMs, stages.GeometryMs, stages.CleanupMs },
                new JsonSerializerOptions { WriteIndented = true }));
            controller.Dismiss();
            capture.WaitForIdleAsync().GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { error = error.Message }));
            return 1;
        }
    }
}
