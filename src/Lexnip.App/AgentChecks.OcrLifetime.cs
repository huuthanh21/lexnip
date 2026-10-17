using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using Windows.Graphics.Imaging;
using Lexnip.App.Platform;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    // Opt-in process/resource observations through the complete native screenshot boundary.
    // No production sampling, test hooks, screenshots, source text or providers are involved.
    internal static async Task<int> RunOcrLifetimeAsync(string imagePath, string reportPath, string engine = "auto", string? gpuFailure = null)
    {
        var observations = new List<object>();
        var assertions = new List<string>();
        var json = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
            object Resources()
            {
                using var process = Process.GetCurrentProcess();
                process.Refresh();
                return new { Utc = DateTime.UtcNow, process.PrivateMemorySize64, process.WorkingSet64, process.HandleCount,
                    Threads = process.Threads.Count, CpuMs = process.TotalProcessorTime.TotalMilliseconds };
            }
            object StageInfo(OcrStages stages) => new { stages.Engine, stages.Detector, stages.Recognizer,
                stages.ExecutionPath, stages.ModelLoadMs, stages.IntegrityMs, stages.MetadataMs, stages.RuntimeSetupMs,
                stages.DetectorLoadMs, stages.RecognizerLoadMs, stages.RecognitionExecutionPath, stages.PreparationMs, stages.DetectionMs,
                stages.RecognitionMs, stages.GeometryMs, stages.GroupingMs, stages.LookupTargetsMs, stages.CleanupMs,
                stages.FailedAttemptMs, stages.FallbackCount, stages.FailureCategory, stages.FailureStage,
                stages.DetectedRegions, stages.RecognizedRegions };
            var execution = engine switch { "cpu" => OcrExecution.Cpu, "gpu" => OcrExecution.Gpu, "hybrid" => OcrExecution.Hybrid, "auto" => OcrExecution.Auto,
                _ => throw new ArgumentException("Lifetime engine must be cpu, gpu or auto.") };
            if (gpuFailure is not null && (engine != "auto" || gpuFailure is not ("init" or "inference")))
                throw new ArgumentException("Forced lifetime GPU failure requires auto and init or inference.");
            var ocr = new PaddleOcr(execution, gpuFailure is null ? null : () => DiagnosticGpuOptions(gpuFailure));
            using (var process = Process.GetCurrentProcess())
                if (process.Modules.Cast<ProcessModule>().Any(module => module.ModuleName.Equals("onnxruntime.dll", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Constructing the OCR operation loaded the native inference runtime.");
            assertions.Add("Constructing an idle OCR operation did not load ONNX Runtime.");
            observations.Add(new { Phase = "idle-before", Resources = Resources() });
            using var file = File.OpenRead(Path.GetFullPath(imagePath));
            using var stream = file.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
            var pixels = new byte[checked(bitmap.PixelWidth * bitmap.PixelHeight * 4)];
            bitmap.CopyToBuffer(pixels.AsBuffer());
            var source = new CapturedDesktop(pixels, bitmap.PixelWidth, bitmap.PixelHeight);
            var monitor = new Native.Rect(0, 0, source.Width, source.Height);
            Native.PowerThrottlingState ReadPowerPolicy()
            {
                var state = new Native.PowerThrottlingState { Version = 1 };
                Native.Require(Native.GetProcessInformation(Native.GetCurrentProcess(), Native.ProcessPowerThrottling,
                    ref state, 12), "read OCR execution policy");
                return state;
            }
            var originalPolicy = ReadPowerPolicy();
            void CheckRestoredPolicy()
            {
                var current = ReadPowerPolicy();
                if (current.ControlMask != originalPolicy.ControlMask || current.StateMask != originalPolicy.StateMask)
                    throw new InvalidOperationException("OCR did not restore the original process power policy.");
            }
            async Task<OcrSnapshot> RecognizeObservedAsync(CapturedDesktop frame, Native.Rect bounds,
                double captureMs, Stopwatch clock, CancellationToken ct = default)
            {
                var operation = ocr.RecognizeAsync(frame, bounds, captureMs, clock, ct);
                bool interactiveObserved = false;
                while (!operation.IsCompleted)
                {
                    var policy = ReadPowerPolicy();
                    interactiveObserved |= (policy.ControlMask & Native.ExecutionSpeedThrottling) != 0 &&
                        (policy.StateMask & Native.ExecutionSpeedThrottling) == 0;
                    await Task.Delay(5);
                }
                try
                {
                    var result = await operation;
                    if (!interactiveObserved) throw new InvalidOperationException("OCR ran without an interactive execution policy.");
                    return result;
                }
                finally { CheckRestoredPolicy(); }
            }
            var total = Stopwatch.StartNew();
            var first = await RecognizeObservedAsync(source, monitor, 0, total);
            if (first.LookupTargets.Length == 0 || first.Stages?.ExecutionPath is not ("CPU" or "DirectML"))
                throw new InvalidOperationException("The supplied fixture did not produce selectable OCR.");
            observations.Add(new { Phase = "first-complete", first.OcrMs, first.TotalMs, Stages = StageInfo(first.Stages), Resources = Resources() });
            if (gpuFailure is not null && (first.Stages.FallbackCount != 1 || first.Stages.ExecutionPath != "CPU"))
                throw new InvalidOperationException("Forced GPU failure did not finish scoped recovery.");
            assertions.Add("Complete screenshot operation returned selectable output after scoped cleanup.");

            // Measure another fresh-session operation after one-time CLR/OpenCV initialization.
            total.Restart();
            var profile = await RecognizeObservedAsync(source, monitor, 0, total);
            observations.Add(new { Phase = "fresh-profile", profile.OcrMs, profile.TotalMs, Stages = StageInfo(profile.Stages!), Resources = Resources() });
            // Aim midway into measured native detection. Timer scheduling is observed rather than assumed.
            var timing = profile.Stages!;
            double cancelAfterMs = timing.IntegrityMs + timing.MetadataMs +
                Math.Max(timing.RuntimeSetupMs + timing.DetectorLoadMs, timing.PreparationMs) + timing.DetectionMs / 2;
            foreach (var delay in new[] { 0d, 50d, cancelAfterMs })
            {
                using var cancellation = new CancellationTokenSource();
                if (delay == 0) cancellation.Cancel(); else cancellation.CancelAfter(TimeSpan.FromMilliseconds(delay));
                total.Restart();
                try
                {
                    await RecognizeObservedAsync(source, monitor, 0, total, cancellation.Token);
                    throw new InvalidOperationException("Canceled operation returned a publishable snapshot.");
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
                observations.Add(new { Phase = "canceled-and-cleaned", CancelAfterMs = delay,
                    ElapsedMs = total.Elapsed.TotalMilliseconds, Resources = Resources() });
            }
            assertions.Add("Pre-canceled, model-load and timed native-operation cancellations returned no snapshot.");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                total.Restart();
                var snapshot = await RecognizeObservedAsync(source, monitor, 0, total);
                if (snapshot.LookupTargets.Length != first.LookupTargets.Length || snapshot.Stages?.ExecutionPath != first.Stages.ExecutionPath)
                    throw new InvalidOperationException("Fresh OCR after cancellation did not reproduce the fixture.");
                observations.Add(new { Phase = "fresh-complete", Attempt = attempt + 1,
                    snapshot.OcrMs, snapshot.TotalMs, Stages = StageInfo(snapshot.Stages), Resources = Resources() });
            }
            assertions.Add("Three fresh operations after cancellation reproduced the complete target count.");
            var blank = new CapturedDesktop(new byte[pixels.Length], source.Width, source.Height);
            total.Restart();
            var empty = await RecognizeObservedAsync(blank, monitor, 0, total);
            if (empty.LookupTargets.Length != 0 || empty.Groups.Length != 0 || empty.Desktop != blank)
                throw new InvalidOperationException("Empty screenshot did not retain its pixels and empty selectable result.");
            assertions.Add("An empty screenshot completed with zero groups/targets and retained native pixels.");
            try
            {
                await RecognizeObservedAsync(source, new(0, 0, source.Width - 1, source.Height), 0, total);
                throw new InvalidOperationException("Invalid screenshot dimensions were accepted.");
            }
            catch (ArgumentException) { }
            CheckRestoredPolicy();
            assertions.Add("Native OCR ran with interactive execution and restored the original power policy after completion, cancellation, empty output and failure.");
            observations.Add(new { Phase = "empty-complete", empty.OcrMs, empty.TotalMs, Stages = StageInfo(empty.Stages!), Resources = Resources() });
            observations.Add(new { Phase = "idle-after", Resources = Resources() });
            await Task.Delay(2000);
            observations.Add(new { Phase = "idle-after-2000ms", Resources = Resources() });
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            observations.Add(new { Phase = "idle-after-explicit-diagnostic-gc", Resources = Resources() });
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { Passed = true, Assertions = assertions,
                Observations = observations, Note = "Process memory includes CLR/native allocator caches and the diagnostic's retained fixture; memory is observed, never required to be zero. Timed cancellation does not prove a particular native stage was active." }, json));
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { Passed = false, Failure = error.Message,
                Assertions = assertions, Observations = observations }, json));
            return 1;
        }
    }
}
