using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
internal static partial class AgentChecks
{
    internal static async Task<int> RunSelectionSmokeAsync()
    {
        var report = new List<string>();
        try
        {
            GetCursorPos(out var cursor); var monitor = MonitorBounds(cursor);
            using var fixture = new LiveFixture(monitor) { OcrText = "Harbor lamps flickered in the rain.\nA weary detective watched the empty street." };
            fixture.ChangeColor(0x00FFFFFF);
            if (!IsWindowVisible(fixture.Hwnd))
                throw new InvalidOperationException("Selection fixture was not presented before capture.");
            await WaitFor(() => LiveFixture.ScreenPixel(new(monitor.Left + 20, monitor.Top + 300)) == 0x00FFFFFF);
            var capture = new DesktopCapture();
            using var controller = new LookupController(capture,new TestProvider());
            using var overlay = new DefinitionOverlay(controller); capture.Overlay = overlay;
            overlay.Start();
            var blank = new Point(monitor.Left+10,monitor.Top+10);
            SendMessage(overlay.Hwnd,DefinitionOverlay.ActivateMessage,blank.X,blank.Y);
            await WaitFor(() => !controller.State.IsLoading);
            var snapshot = controller.State.Snapshot ?? throw new InvalidOperationException("No real OCR snapshot.");
            if (snapshot.Stages is not { Engine: "PP-OCRv6", ExecutionPath: "CPU" or "DirectML" })
                throw new InvalidOperationException("Live activation did not use the replacement OCR operation.");
            var word = snapshot.Words.First(w => OcrSnapshot.CleanWord(w.Text) == "detective");
            var target = new Point((word.Bounds.Left+word.Bounds.Right)/2,(word.Bounds.Top+word.Bounds.Bottom)/2);
            if (controller.State.Mode != LookupMode.Selection || capture.Count != 1) throw new InvalidOperationException("Away routing failed.");
            overlay.InvokeOnThread(() =>
            {
                SendMessage(overlay.Hwnd, 0x0200, 0, (nint)(((target.Y - monitor.Top) << 16) | ((target.X - monitor.Left) & 0xffff)));
                InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); DwmFlush();
            });
            if (snapshot.Desktop is not { } desktop || desktop.Width != monitor.Width || desktop.Height != monitor.Height)
                throw new InvalidOperationException("Selection did not retain native-resolution capture pixels.");
            if (LiveFixture.ScreenPixel(new(monitor.Left + 20, monitor.Top + 300)) != 0x006B6B6B)
                throw new InvalidOperationException("Selection backdrop was not dimmed on screen.");
            // This image contains only the app's synthetic fullscreen fixture.
            using (var preview = MonitorOcr.Capture(monitor, Math.Max(monitor.Width, monitor.Height)))
            using (var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream())
            {
                var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
                encoder.SetSoftwareBitmap(preview); await encoder.FlushAsync(); stream.Seek(0);
                using var output = File.Create(Path.Combine(AppContext.BaseDirectory, "selection-preview.png"));
                await stream.AsStreamForRead().CopyToAsync(output);
            }
            report.Add("PASS native-resolution captured text containers, dimmed desktop and hovered word rendered; own-fixture selection-preview.png saved.");
            fixture.OcrText = "Harbor lamps flickered in the rain.\nA weary navigator watched the empty street.";
            // Own-process text repaint, while native selection remains visible. No input injection.
            fixture.ChangeColor(0x00FFFFFF);
            SendMessage(overlay.Hwnd,DefinitionOverlay.ClickMessage,target.X,target.Y);
            await WaitFor(() => controller.State.Definition is not null);
            if (controller.State.Context?.Word != "detective" || capture.Count != 1 || !ReferenceEquals(snapshot,controller.State.Snapshot)) throw new InvalidOperationException("Changing fixture invalidated snapshot.");
            report.Add("PASS changing live desktop text retains original detective positions/context and capture count=1 on selection click.");
            await Task.Delay(100);
            SendMessage(overlay.Hwnd,DefinitionOverlay.ClickMessage,blank.X,blank.Y);
            await Task.Delay(50);
            if (controller.State.Mode != LookupMode.Selection) throw new InvalidOperationException("Blank click dismissed selection.");
            SendMessage(overlay.Hwnd,DefinitionOverlay.ActivateMessage,blank.X,blank.Y);
            await WaitFor(() => capture.Count == 2 && !controller.State.IsLoading);
            var refreshed = controller.State.Snapshot!;
            if (refreshed.Words.Any(w => OcrSnapshot.CleanWord(w.Text) == "detective") || !refreshed.Words.Any(w => OcrSnapshot.CleanWord(w.Text) == "navigator")) throw new InvalidOperationException("Explicit refresh did not use changed fixture.");
            if (refreshed.Words.Any(w => w.Text.Contains("Synonyms",StringComparison.OrdinalIgnoreCase) || w.Text.Contains("Finding",StringComparison.OrdinalIgnoreCase) || w.Text.Contains("Retry",StringComparison.OrdinalIgnoreCase) || w.Text.Contains("Lexnip",StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Lexnip overlay contaminated refreshed OCR.");
            report.Add($"PASS explicit activation refresh captures navigator with own overlay excluded; capture count=2; firstOcrMs={snapshot.TotalMs:F1}; refreshedOcrMs={refreshed.TotalMs:F1}.");
            SendMessage(overlay.Hwnd,DefinitionOverlay.DismissMessage,0,0);
            await WaitFor(() => !controller.State.IsOpen && !IsWindowVisible(overlay.Hwnd));
            if (controller.State.Snapshot is not null || overlay.ViewState.Snapshot is not null)
                throw new InvalidOperationException("Dismissal retained the completed screenshot/snapshot.");
            var canceled = controller.ActivateAsync(blank);
            await WaitFor(() => capture.Count == 3);
            controller.Dismiss();
            await canceled; await capture.WaitForIdleAsync();
            if (controller.State.IsOpen || controller.State.Snapshot is not null)
                throw new InvalidOperationException("Canceled live OCR published after dismissal.");
            report.Add("PASS dismissal during real on-demand OCR completed gate cleanup without publishing a snapshot.");
            var obsolete = controller.ActivateAsync(blank);
            await WaitFor(() => capture.Count == 4);
            var replacement = controller.ActivateAsync(blank);
            if (controller.State.Snapshot is not null)
                throw new InvalidOperationException("Replacement retained a prior activation snapshot.");
            await Task.WhenAll(obsolete, replacement);
            if (capture.Count != 5 || controller.State.Snapshot?.Stages?.ExecutionPath is not ("CPU" or "DirectML") ||
                controller.State.Snapshot.Words.Any(w => OcrSnapshot.CleanWord(w.Text) == "detective"))
                throw new InvalidOperationException("Rapid replacement did not capture one fresh OCR result after cleanup.");
            report.Add("PASS rapid replacement cancels obsolete live OCR and publishes one fresh screenshot after serialized cleanup.");
            var quitting = controller.ActivateAsync(blank);
            await WaitFor(() => capture.Count == 6);
            controller.Dispose();
            await quitting; await capture.WaitForIdleAsync();
            overlay.Dispose();
            if (!overlay.HooksRemoved || IsWindow(overlay.Hwnd) || controller.State.Snapshot is not null || overlay.ViewState.Snapshot is not null)
                throw new InvalidOperationException("Native selection cleanup retained a screenshot or window.");
            report.Add("PASS native blank click retains selection; dismiss message closes selection/definition; Quit removes both hooks/window.");
            report.Add("PASS Quit during real on-demand OCR waits for cleanup and retains no controller/overlay snapshot.");
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"selection-smoke.txt"), report);
            return 0;
        }
        catch (Exception error) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"selection-smoke.txt"),"FAIL "+error.Message); return 1; }
    }
    static async Task WaitFor(Func<bool> ready)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!ready()) { if (timer.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException("Selection smoke timed out."); await Task.Delay(20); }
    }
}
