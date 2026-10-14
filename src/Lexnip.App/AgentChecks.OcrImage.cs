using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Lexnip.App.Platform;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    // Explicit file replay only; normal captures never persist recognized text or pixels.
    internal static async Task<int> RunOcrImageAsync(string imagePath, string reportPath, string[]? clickPoints = null)
    {
        var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        try
        {
            var arguments = (clickPoints ?? []).ToList();
            string engine = "windows";
            int engineIndex = arguments.IndexOf("--engine");
            if (engineIndex >= 0)
            {
                if (engineIndex + 1 >= arguments.Count) throw new ArgumentException("Replay engine must be windows or cpu.");
                engine = arguments[engineIndex + 1];
                arguments.RemoveRange(engineIndex, 2);
            }
            if (engine is not ("windows" or "cpu")) throw new ArgumentException("Replay engine must be windows or cpu.");
            var origin = new Native.Point(0, 0);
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
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));
            using var stream = await file.OpenReadAsync();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var pixels = new byte[checked(bitmap.PixelWidth * bitmap.PixelHeight * 4)];
            bitmap.CopyToBuffer(pixels.AsBuffer());
            var source = new CapturedDesktop(pixels, bitmap.PixelWidth, bitmap.PixelHeight);
            var monitor = new Native.Rect(origin.X, origin.Y, checked(origin.X + source.Width), checked(origin.Y + source.Height));
            var snapshot = engine == "cpu"
                ? await new PaddleOcr().RecognizeAsync(source, monitor, 0, total)
                : await new MonitorOcr().RecognizeAsync(source, monitor, 0, total);
            object Bounds(Native.Rect bounds) => new { bounds.Left, bounds.Top, bounds.Right, bounds.Bottom };
            object Target(CapturedWord word)
            {
                var context = snapshot.Context(word);
                return new { Text = context.Word, Bounds = Bounds(word.Bounds), SourceText = (word.SourceWord ?? word).Text,
                    word.SourceStart, Context = new { context.Text, context.TargetStart },
                    Group = Array.FindIndex(snapshot.Blocks, block => block.Any(line => line.Words.Contains(word.SourceWord ?? word))) };
            }
            var report = new
            {
                SchemaVersion = 1, Engine = snapshot.Stages?.Engine ?? "Windows.Media.Ocr",
                Preprocessing = engine == "cpu" ? $"BGR, longest side {PaddleOcr.DetectorTarget}, dimensions rounded to 32; native perspective crops, height 48" : "GDI HALFTONE, uniform 2x capped at engine maximum",
                Stages = snapshot.Stages is { } stages ? new { stages.Engine, stages.Detector, stages.Recognizer,
                    stages.ExecutionPath, stages.ModelLoadMs, stages.PreparationMs, stages.DetectionMs,
                    stages.RecognitionMs, stages.GeometryMs, stages.GroupingMs, stages.LookupTargetsMs,
                    stages.DetectedRegions, stages.RecognizedRegions, stages.DetectorTarget,
                    stages.RegionThreshold, stages.BitmapThreshold, stages.RecognitionThreshold } : null,
                NativeWidth = source.Width, NativeHeight = source.Height, MonitorLeft = monitor.Left, MonitorTop = monitor.Top,
                snapshot.ImageWidth, snapshot.ImageHeight,
                snapshot.CaptureMs, snapshot.OcrMs, snapshot.TotalMs,
                Lines = snapshot.Lines.Select(line => new { line.Text, Bounds = Bounds(line.Bounds), line.DetectorConfidence, line.RecognitionConfidence,
                    Words = line.Words.Select(word => new { word.Text, Bounds = Bounds(word.Bounds) }) }),
                Groups = snapshot.Blocks.Select((block, index) => new { Index = index,
                    Text = string.Join(" ", block.Select(line => line.Text)), Lines = block.Select(line => Array.IndexOf(snapshot.Lines, line)) }),
                Targets = snapshot.LookupTargets.Select(Target),
                Clicks = points.Select(point => new { point.X, point.Y,
                    Target = snapshot.SelectionTarget(point) is { } target ? Target(target) : null,
                    DirectTarget = snapshot.SelectionTarget(point, padding: 0) is { } direct ? Target(direct) : null })
            };
            File.WriteAllText(reportPath, JsonSerializer.Serialize(report, options));
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(reportPath, JsonSerializer.Serialize(new { SchemaVersion = 1, Failure = error.Message }, options));
            return 1;
        }
    }
}
