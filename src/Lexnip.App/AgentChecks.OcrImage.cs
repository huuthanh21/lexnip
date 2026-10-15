using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using Windows.Graphics.Imaging;
using Lexnip.App.Platform;
using Microsoft.ML.OnnxRuntime;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    // Explicit file replay only; normal captures never persist recognized text or pixels.
    internal static async Task<int> RunOcrImageAsync(string imagePath, string reportPath, string[]? clickPoints = null)
    {
        var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        using var cancellation = new CancellationTokenSource();
        try
        {
            var arguments = (clickPoints ?? []).ToList();
            string engine = "windows";
            int engineIndex = arguments.IndexOf("--engine");
            if (engineIndex >= 0)
            {
                if (engineIndex + 1 >= arguments.Count) throw new ArgumentException("Replay engine must be windows, cpu, gpu, hybrid or auto.");
                engine = arguments[engineIndex + 1];
                arguments.RemoveRange(engineIndex, 2);
            }
            if (engine is not ("windows" or "cpu" or "gpu" or "hybrid" or "auto")) throw new ArgumentException("Replay engine must be windows, cpu, gpu, hybrid or auto.");
            string? gpuFailure = null;
            int failureIndex = arguments.IndexOf("--gpu-failure");
            if (failureIndex >= 0)
            {
                if (failureIndex + 1 >= arguments.Count || engine != "auto") throw new ArgumentException("Forced GPU failure requires auto replay.");
                gpuFailure = arguments[failureIndex + 1];
                if (gpuFailure is not ("init" or "inference")) throw new ArgumentException("GPU failure must be init or inference.");
                arguments.RemoveRange(failureIndex, 2);
            }
            int? cancelAfterMs = null;
            int cancelIndex = arguments.IndexOf("--cancel-after");
            if (cancelIndex >= 0)
            {
                if (cancelIndex + 1 >= arguments.Count || !int.TryParse(arguments[cancelIndex + 1], out int delay) || delay < 0)
                    throw new ArgumentException("Replay cancellation requires a nonnegative millisecond delay.");
                cancelAfterMs = delay;
                arguments.RemoveRange(cancelIndex, 2);
            }
            var origin = new Native.Point(0, 0);
            Native.Point? cursor = null;
            int cursorIndex = arguments.IndexOf("--cursor");
            if (cursorIndex >= 0)
            {
                if (cursorIndex + 1 >= arguments.Count) throw new ArgumentException("Replay cursor must be x,y.");
                var pair = arguments[cursorIndex + 1].Split(',');
                if (pair.Length != 2) throw new ArgumentException("Replay cursor must be x,y.");
                cursor = new(int.Parse(pair[0]), int.Parse(pair[1]));
                arguments.RemoveRange(cursorIndex, 2);
            }
            int originIndex = arguments.IndexOf("--origin");
            if (originIndex >= 0)
            {
                if (originIndex + 1 >= arguments.Count) throw new ArgumentException("Replay origin must be x,y.");
                var pair = arguments[originIndex + 1].Split(',');
                if (pair.Length != 2) throw new ArgumentException("Replay origin must be x,y.");
                origin = new(int.Parse(pair[0]), int.Parse(pair[1]));
                arguments.RemoveRange(originIndex, 2);
            }
            var points = arguments.Select(value =>
            {
                var pair = value.Split(',');
                if (pair.Length != 2) throw new ArgumentException("Click points must be x,y in native image coordinates.");
                return new Native.Point(int.Parse(pair[0]), int.Parse(pair[1]));
            }).ToArray();
            var total = Stopwatch.StartNew();
            using var file = File.OpenRead(Path.GetFullPath(imagePath));
            using var stream = file.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var pixels = new byte[checked(bitmap.PixelWidth * bitmap.PixelHeight * 4)];
            bitmap.CopyToBuffer(pixels.AsBuffer());
            var source = new CapturedDesktop(pixels, bitmap.PixelWidth, bitmap.PixelHeight);
            var monitor = new Native.Rect(origin.X, origin.Y, checked(origin.X + source.Width), checked(origin.Y + source.Height));
            if (cancelAfterMs == 0) cancellation.Cancel();
            else if (cancelAfterMs is int delay) cancellation.CancelAfter(delay);
            var snapshot = engine != "windows"
                ? await new PaddleOcr(engine switch { "cpu" => OcrExecution.Cpu, "gpu" => OcrExecution.Gpu, "hybrid" => OcrExecution.Hybrid, _ => OcrExecution.Auto },
                    gpuFailure is null ? null : () => DiagnosticGpuOptions(gpuFailure)).RecognizeAsync(source, monitor, 0, total, cancellation.Token, cursor)
                : await new MonitorOcr().RecognizeAsync(source, monitor, 0, total, cancellation.Token);
            if (!ReferenceEquals(snapshot.Desktop, source)) throw new InvalidOperationException("Replay replaced its frozen native frame.");
            object Bounds(Native.Rect bounds) => new { bounds.Left, bounds.Top, bounds.Right, bounds.Bottom };
            object Target(CapturedWord word)
            {
                var context = snapshot.Context(word);
                return new { Text = context.Word, Bounds = Bounds(word.Bounds), SourceText = (word.SourceWord ?? word).Text,
                    word.SourceStart, Context = new { context.Text, context.TargetStart },
                    Group = Array.FindIndex(snapshot.Groups, group => group.Contains(word.SourceWord ?? word)) };
            }
            var report = new
            {
                SchemaVersion = 1, Engine = snapshot.Stages?.Engine ?? "Windows.Media.Ocr",
                Preprocessing = engine != "windows" ? $"BGR, longest side {snapshot.Stages!.DetectorTarget}, dimensions rounded to 32; native perspective crops, height 48" : "GDI HALFTONE, uniform 2x capped at engine maximum",
                Stages = snapshot.Stages is { } stages ? new { stages.Engine, stages.Detector, stages.Recognizer,
                    stages.ExecutionPath, stages.ModelLoadMs, stages.IntegrityMs, stages.MetadataMs, stages.RuntimeSetupMs,
                    stages.DetectorLoadMs, stages.RecognizerLoadMs, stages.PreparationMs, stages.DetectionMs,
                    stages.RecognitionMs, stages.GeometryMs, stages.GroupingMs, stages.LookupTargetsMs, stages.CleanupMs,
                    stages.RecognitionInferenceMs, stages.DecodeMs, stages.RecognitionBatches, stages.RecognitionInputFloats, stages.RecognitionOutputBytes,
                    stages.RecognitionRegions, stages.CursorFiltered, stages.CursorFallback, stages.RecognitionExecutionPath,
                    stages.FailedAttemptMs, stages.FallbackCount, stages.FailureCategory, stages.FailureStage,
                    stages.DetectedRegions, stages.RecognizedRegions, stages.DetectorTarget,
                    stages.RegionThreshold, stages.BitmapThreshold, stages.RecognitionThreshold } : null,
                NativeWidth = source.Width, NativeHeight = source.Height, MonitorLeft = monitor.Left, MonitorTop = monitor.Top,
                snapshot.ImageWidth, snapshot.ImageHeight,
                snapshot.CaptureMs, snapshot.OcrMs, snapshot.TotalMs,
                Lines = snapshot.Lines.Select(line => new { line.Text, Bounds = Bounds(line.Bounds), line.DetectorConfidence, line.RecognitionConfidence,
                    Words = line.Words.Select(word => new { word.Text, Bounds = Bounds(word.Bounds) }) }),
                Groups = snapshot.Groups.Select((group, index) => new { Index = index,
                    group.Text, Lines = group.Lines.Select(line => Array.IndexOf(snapshot.Lines, line)) }),
                Targets = snapshot.LookupTargets.Select(Target),
                Clicks = points.Select(point => new { point.X, point.Y,
                    Target = snapshot.SelectionTarget(point) is { } target ? Target(target) : null,
                    DirectTarget = snapshot.SelectionTarget(point, padding: 0) is { } direct ? Target(direct) : null })
            };
            File.WriteAllText(reportPath, JsonSerializer.Serialize(report, options));
            return 0;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { SchemaVersion = 1, Canceled = true }, options));
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { SchemaVersion = 1, Failure = error.Message }, options));
            return 1;
        }
    }

    // Only explicit replay configures real native errors. The live operation uses
    // its ordinary SessionOptions; there are no callbacks between processing stages.
    static SessionOptions DiagnosticGpuOptions(string failure)
    {
        var options = new SessionOptions { EnableMemoryPattern = false, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL };
        try
        {
            options.AppendExecutionProvider_DML(failure == "init" ? int.MaxValue : 0);
            if (failure == "inference") options.AddFreeDimensionOverrideByName("DynamicDimension.1", 32);
            return options;
        }
        catch { options.Dispose(); throw; }
    }
}
