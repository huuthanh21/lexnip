using System.Diagnostics;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal sealed class DesktopCapture(MonitorOcr ocr) : IMonitorCapture
{
    readonly SemaphoreSlim gate = new(1);
    internal DefinitionOverlay? Overlay;
    internal nint ShellHwnd;
    internal int Count;
    public async Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            return await Task.Run(async () =>
            {
                ct.ThrowIfCancellationRequested();
                var total = Stopwatch.StartNew(); var monitor = MonitorBounds(cursor);
                bool shellVisible = IsWindowVisible(ShellHwnd) && !IsIconic(ShellHwnd);
                var capture = Stopwatch.StartNew();
                Windows.Graphics.Imaging.SoftwareBitmap? bitmap = null;
                CapturedDesktop? desktop = null;
                try
                {
                    Overlay?.HideForCapture();
                    if (shellVisible)
                    {
                        ShowWindowAsync(ShellHwnd, 0);
                        var hiding = Stopwatch.StartNew();
                        while (IsWindowVisible(ShellHwnd) && hiding.ElapsedMilliseconds < 1000) await Task.Delay(5, ct);
                        if (IsWindowVisible(ShellHwnd)) throw new InvalidOperationException("Cannot hide Lexnip settings for clean capture.");
                    }
                    DwmFlush(); ct.ThrowIfCancellationRequested(); Interlocked.Increment(ref Count);
                    bitmap = MonitorOcr.Capture(monitor, ocr.MaximumDimension, out desktop);
                }
                finally
                {
                    if (shellVisible && IsWindow(ShellHwnd)) ShowWindowAsync(ShellHwnd, 8);
                    Overlay?.RestoreAfterCapture();
                }
                capture.Stop();
                using (bitmap)
                {
                    ct.ThrowIfCancellationRequested();
                    var result = (await ocr.RecognizeAsync(bitmap!, monitor, capture.Elapsed.TotalMilliseconds, total)) with { Desktop = desktop };
                    ct.ThrowIfCancellationRequested();
                    AppEvidence.Write("capture-complete", $"count={Count}; captureMs={result.CaptureMs:F1}; ocrMs={result.OcrMs:F1}; totalMs={result.TotalMs:F1}; words={result.Words.Length}; ownUiExcluded=true");
                    return result;
                }
            }, ct);
        }
        finally { gate.Release(); }
    }
}
