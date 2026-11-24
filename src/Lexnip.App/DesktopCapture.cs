using System.Diagnostics;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal sealed class DesktopCapture : IMonitorCapture
{
    readonly PaddleOcr ocr = new(); // A stateless operation; models are opened only by RecognizeAsync.
    readonly SemaphoreSlim gate = new(1);
    internal DefinitionOverlay? Overlay;
    internal nint ShellHwnd;
    internal int Count;
    internal async Task WaitForIdleAsync()
    {
        await gate.WaitAsync();
        gate.Release();
    }
    public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct) => CaptureAsync(cursor, ct, null);
    public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct, Action? onFrameCaptured) =>
        CaptureAsync(cursor, cursor, ct, onFrameCaptured);
    public Task<OcrSnapshot> CaptureSelectionAsync(Point monitorPoint, CancellationToken ct, Action? onFrameCaptured) =>
        CaptureAsync(monitorPoint, null, ct, onFrameCaptured);
    async Task<OcrSnapshot> CaptureAsync(Point monitorPoint, Point? cursor, CancellationToken ct, Action? onFrameCaptured)
    {
        await gate.WaitAsync(ct);
        try
        {
            return await Task.Run(async () =>
            {
                ct.ThrowIfCancellationRequested();
                var total = Stopwatch.StartNew(); var monitor = MonitorBounds(monitorPoint);
                bool shellVisible = IsWindowVisible(ShellHwnd) && !IsIconic(ShellHwnd);
                var capture = Stopwatch.StartNew();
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
                    desktop = MonitorOcr.CaptureNative(monitor);
                }
                finally
                {
                    if (shellVisible && IsWindow(ShellHwnd)) ShowWindowAsync(ShellHwnd, 8);
                    Overlay?.RestoreAfterCapture();
                }
                capture.Stop();
                ct.ThrowIfCancellationRequested();
                onFrameCaptured?.Invoke();
                var result = await ocr.RecognizeAsync(desktop!, monitor, capture.Elapsed.TotalMilliseconds, total, ct, cursor);
                ct.ThrowIfCancellationRequested();
                var stages = result.Stages!;
                AppEvidence.Write("capture-complete", $"count={Count}; engine={stages.Engine}; detector={stages.Detector}; recognizer={stages.Recognizer}; path={stages.ExecutionPath}; recognitionPath={stages.RecognitionExecutionPath}; fallbackCount={stages.FallbackCount}; failureCategory={stages.FailureCategory ?? "none"}; failureStage={stages.FailureStage ?? "none"}; failedAttemptMs={stages.FailedAttemptMs:F1}; captureMs={result.CaptureMs:F1}; modelLoadMs={stages.ModelLoadMs:F1}; integrityMs={stages.IntegrityMs:F1}; metadataMs={stages.MetadataMs:F1}; runtimeSetupMs={stages.RuntimeSetupMs:F1}; detectorLoadMs={stages.DetectorLoadMs:F1}; recognizerLoadMs={stages.RecognizerLoadMs:F1}; preparationMs={stages.PreparationMs:F1}; detectionMs={stages.DetectionMs:F1}; recognitionMs={stages.RecognitionMs:F1}; recognitionInferenceMs={stages.RecognitionInferenceMs:F1}; decodeMs={stages.DecodeMs:F1}; batches={stages.RecognitionBatches}; recognizedRegions={stages.RecognizedRegions}; detectedRegions={stages.DetectedRegions}; processedRegions={stages.RecognitionRegions}; recognitionInputFloats={stages.RecognitionInputFloats}; recognitionOutputBytes={stages.RecognitionOutputBytes}; cursorFiltered={stages.CursorFiltered}; cursorFallback={stages.CursorFallback}; geometryMs={stages.GeometryMs:F1}; groupingMs={stages.GroupingMs:F1}; targetsMs={stages.LookupTargetsMs:F1}; cleanupMs={stages.CleanupMs:F1}; ocrMs={result.OcrMs:F1}; totalMs={result.TotalMs:F1}; words={result.Words.Length}; ownUiExcluded=true");
                return result;
            }, ct);
        }
        finally { gate.Release(); }
    }
}
