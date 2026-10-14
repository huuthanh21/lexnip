using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Clipper2Lib;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using Rect = Lexnip.App.Platform.Native.Rect;

namespace Lexnip.App.Platform;

internal enum OcrExecution { Auto, Cpu, Gpu }

// Complete native-pixel-to-snapshot operation. No model/session exists before an explicit call.
internal sealed class PaddleOcr(OcrExecution execution = OcrExecution.Auto, Func<SessionOptions>? gpuOptions = null)
{
    // Frozen screenshot evidence: 1280/.8 omitted ordinary regions; 1920/.4 preserves them.
    internal const int DetectorTarget = 1920;
    internal const int GpuDetectorTarget = 2560;
    internal const float RegionThreshold = .4f;
    internal const float BitmapThreshold = .2f;
    internal const float RecognitionThreshold = .65f;
    internal const float GpuRegionThreshold = .45f;
    internal Task<OcrSnapshot> RecognizeAsync(CapturedDesktop source, Rect monitor, double captureMs,
        Stopwatch total, CancellationToken ct = default) => Task.Run(() => Recognize(source, monitor, captureMs, total, ct), ct);

    OcrSnapshot Recognize(CapturedDesktop source, Rect monitor, double captureMs, Stopwatch total, CancellationToken ct)
    {
        if (source.Width != monitor.Width || source.Height != monitor.Height || source.Width <= 0 || source.Height <= 0 ||
            source.Pixels.Length != checked(source.Width * source.Height * 4))
            throw new ArgumentException("Native screenshot dimensions do not match the monitor.");
        var operation = Stopwatch.StartNew();
        string? failureCategory = null, failureStage = null;
        double failedMs = 0;
        OcrSnapshot snapshot;
        if (execution != OcrExecution.Cpu)
        {
            var attempt = new Attempt();
            try { snapshot = RecognizeScoped(source, monitor, captureMs, total, ct, true, attempt); }
            catch (Exception error) when (Recoverable(error))
            {
                // Scoped unwinding disposes the entire GPU attempt before recovery.
                // Cancellation (including a Run termination) must never start CPU work.
                ct.ThrowIfCancellationRequested();
                if (execution == OcrExecution.Gpu) throw;
                failureCategory = error switch {
                    OnnxRuntimeException => "runtime", InvalidDataException => "model-integrity",
                    IOException => "model-access", _ => "runtime-unavailable" };
                failureStage = attempt.Stage;
                failedMs = operation.Elapsed.TotalMilliseconds;
                AppEvidence.Write("ocr-fallback", $"engine=PP-OCRv6; failedPath=DirectML; failedDetector=small; recognizer=tiny; category={failureCategory}; stage={failureStage}; failedAttemptMs={failedMs:F1}; recoveryPath=CPU; recoveryDetector=tiny; attempt=1");
                snapshot = RecognizeScoped(source, monitor, captureMs, total, ct, false, new());
            }
        }
        else snapshot = RecognizeScoped(source, monitor, captureMs, total, ct, false, new());
        // Every using has finished; recovery has rebuilt its own inputs from source.
        double ocrMs = operation.Elapsed.TotalMilliseconds;
        ct.ThrowIfCancellationRequested();
        return snapshot with { OcrMs = ocrMs, TotalMs = total.Elapsed.TotalMilliseconds,
            Stages = snapshot.Stages! with { CleanupMs = Math.Max(0, ocrMs - failedMs - snapshot.OcrMs),
                FailedAttemptMs = failedMs, FallbackCount = failureCategory is null ? 0 : 1,
                FailureCategory = failureCategory, FailureStage = failureStage } };
    }

    static bool Recoverable(Exception error) => error is OnnxRuntimeException or IOException or InvalidDataException
        or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException;
    sealed class Attempt { internal string Stage = "model-load"; }

    OcrSnapshot RecognizeScoped(CapturedDesktop source, Rect monitor, double captureMs, Stopwatch total, CancellationToken ct,
        bool gpu, Attempt attempt)
    {
        if (source.Width != monitor.Width || source.Height != monitor.Height || source.Width <= 0 || source.Height <= 0 ||
            source.Pixels.Length != checked(source.Width * source.Height * 4))
            throw new ArgumentException("Native screenshot dimensions do not match the monitor.");
        ct.ThrowIfCancellationRequested();
        var operation = Stopwatch.StartNew();
        var stage = Stopwatch.StartNew();
        var root = Path.Combine(AppContext.BaseDirectory, "Assets", "Ocr");
        string detectorModel = gpu ? "small" : "tiny";
        int detectorTarget = gpu ? GpuDetectorTarget : DetectorTarget;
        float regionThreshold = gpu ? GpuRegionThreshold : RegionThreshold;
        Verify(root, detectorModel + "-det.onnx", gpu ? "d73e0058b7a8086bbd57f3d10b8bcd4ff95363f67e06e2762b5e814fe9c9410e" : "193bab7a04fca699a6c82e6abb5b81bdb28177f0abd4062552b04908dafb19f8", ct);
        Verify(root, detectorModel + "-det.yml", gpu ? "193f435274bf9f0b5f71a929bbfbcf148282df7e633b34e7c373e8f44741b516" : "3ac018be6f97499a08faa3bbdeb33640968d9307f6736d152902747a9f259593", ct);
        Verify(root, "tiny-rec.onnx", "9ef676d6ed3c88256a2d92c640c44f25b0c40947e111b14b8be8f594091563e6", ct);
        Verify(root, "tiny-rec.yml", "66170210bad538e83fff3c4a3867e547d6bf20b50d64b20347c4b913f3034ea1", ct);
        Verify(root, "ppocrv6_tiny_dict.txt", "c5cbe34ef40c29c4df07ed012bf96569cb69a2d2a01a07027e9f13cb832bd9cd", ct);
        string[] classes = ["", ..File.ReadAllLines(Path.Combine(root, "ppocrv6_tiny_dict.txt")), " "];
        if (classes.Length != 6906) throw new InvalidDataException("OCR character table does not match the tiny recognizer.");
        ct.ThrowIfCancellationRequested();
        using var options = gpu && gpuOptions is not null ? gpuOptions() : new SessionOptions();
        options.EnableMemoryPattern = false;
        options.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL;
        if (gpu && gpuOptions is null) options.AppendExecutionProvider_DML(0);
        // Session construction is synchronous: cancellation prevents the next stage, never concurrent disposal.
        ct.ThrowIfCancellationRequested();
        using var detector = new InferenceSession(Path.Combine(root, detectorModel + "-det.onnx"), options);
        ct.ThrowIfCancellationRequested();
        using var recognizer = new InferenceSession(Path.Combine(root, "tiny-rec.onnx"), options);
        ct.ThrowIfCancellationRequested();
        Contract(detector, 4, null);
        Contract(recognizer, 3, classes.Length);
        double loadMs = stage.Elapsed.TotalMilliseconds;

        attempt.Stage = "preparation";
        stage.Restart();
        using var bgra = new Mat(source.Height, source.Width, MatType.CV_8UC4);
        Marshal.Copy(source.Pixels, 0, bgra.Data, source.Pixels.Length);
        using var native = new Mat();
        Cv2.CvtColor(bgra, native, ColorConversionCodes.BGRA2BGR);
        double ratio = (double)detectorTarget / Math.Max(source.Width, source.Height);
        int width = Math.Max(32, (int)Math.Round((int)(source.Width * ratio) / 32d) * 32);
        int height = Math.Max(32, (int)Math.Round((int)(source.Height * ratio) / 32d) * 32);
        using var resized = new Mat();
        Cv2.Resize(native, resized, new Size(width, height), 0, 0, InterpolationFlags.Linear);
        var detectorTensor = ImageTensor(resized, width, detection: true);
        double preparationMs = stage.Elapsed.TotalMilliseconds;
        ct.ThrowIfCancellationRequested();

        attempt.Stage = "detection";
        stage.Restart();
        using var detOutput = Run(detector, detectorTensor, ct);
        var map = detOutput.Single().AsTensor<float>();
        if (map.Dimensions.Length != 4 || map.Dimensions[0] != 1 || map.Dimensions[1] != 1)
            throw new InvalidDataException("Unexpected detector probability map.");
        double detectionMs = stage.Elapsed.TotalMilliseconds;
        ct.ThrowIfCancellationRequested();
        stage.Restart();
        attempt.Stage = "geometry";
        var regions = Regions(map, source.Width, source.Height, regionThreshold, ct);
        double geometryMs = stage.Elapsed.TotalMilliseconds;
        double recognitionMs = 0;
        int recognized = 0;
        var lines = new List<CapturedLine>();
        foreach (var region in regions)
        {
            ct.ThrowIfCancellationRequested();
            stage.Restart();
            using var crop = Rectify(native, region.Quad);
            int validWidth = Math.Max(1, Math.Min(3200, (int)Math.Ceiling(48d * crop.Pixels.Width / crop.Pixels.Height)));
            int tensorWidth = Math.Max(320, validWidth);
            using var recImage = new Mat();
            Cv2.Resize(crop.Pixels, recImage, new Size(validWidth, 48), 0, 0, InterpolationFlags.Linear);
            var input = ImageTensor(recImage, tensorWidth, detection: false);
            geometryMs += stage.Elapsed.TotalMilliseconds;
            ct.ThrowIfCancellationRequested();
            stage.Restart();
            attempt.Stage = "recognition";
            using var output = Run(recognizer, input, ct);
            var probabilities = output.Single().AsTensor<float>();
            ct.ThrowIfCancellationRequested();
            var emissions = Decode(probabilities, classes);
            recognitionMs += stage.Elapsed.TotalMilliseconds;
            ct.ThrowIfCancellationRequested();
            if (emissions.Count == 0 || emissions.Average(e => e.Confidence) < RecognitionThreshold) continue;
            recognized++;
            stage.Restart();
            attempt.Stage = "geometry";
            var text = string.Concat(emissions.Select(e => e.Text));
            var characters = Characters(emissions, probabilities.Dimensions[1], tensorWidth, validWidth, crop, monitor);
            var words = Regex.Matches(text, @"\S+").Select(m =>
            {
                var alignment = characters.Where(c => c.SourceStart < m.Index + m.Length && c.SourceStart + c.Text.Length > m.Index)
                    .Select(c => c with { SourceStart = c.SourceStart - m.Index }).ToArray();
                return new CapturedWord(m.Value, Bounds(alignment.SelectMany(c => c.Corners), monitor)) { Alignment = alignment };
            }).Where(w => w.Bounds.Width > 0 && w.Bounds.Height > 0).ToArray();
            if (words.Length > 0) lines.Add(new(words) { DetectorConfidence = region.Confidence,
                RecognitionConfidence = emissions.Average(e => e.Confidence) });
            geometryMs += stage.Elapsed.TotalMilliseconds;
        }
        ct.ThrowIfCancellationRequested();
        stage.Restart();
        attempt.Stage = "grouping";
        var snapshot = new OcrSnapshot(lines.OrderBy(l => l.Bounds.Top).ThenBy(l => l.Bounds.Left).ToArray(), width, height,
            captureMs, operation.Elapsed.TotalMilliseconds, total.Elapsed.TotalMilliseconds) { Desktop = source };
        _ = snapshot.Blocks;
        double groupingMs = stage.Elapsed.TotalMilliseconds;
        ct.ThrowIfCancellationRequested();
        stage.Restart();
        attempt.Stage = "lookup-targets";
        _ = snapshot.LookupTargets;
        double targetsMs = stage.Elapsed.TotalMilliseconds;
        ct.ThrowIfCancellationRequested();
        return snapshot with { OcrMs = operation.Elapsed.TotalMilliseconds, TotalMs = total.Elapsed.TotalMilliseconds,
            Stages = new("PP-OCRv6", detectorModel, "tiny", gpu ? "DirectML" : "CPU", loadMs, preparationMs, detectionMs,
                recognitionMs, geometryMs, groupingMs, targetsMs, regions.Count, recognized)
                { DetectorTarget = detectorTarget, RegionThreshold = regionThreshold,
                  BitmapThreshold = BitmapThreshold, RecognitionThreshold = RecognitionThreshold } };
    }

    static void Verify(string root, string file, string hash, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var stream = File.OpenRead(Path.Combine(root, file));
        if (!Convert.ToHexStringLower(SHA256.HashData(stream)).Equals(hash, StringComparison.Ordinal))
            throw new InvalidDataException("Bundled OCR asset integrity check failed: " + file);
    }
    static void Contract(InferenceSession session, int outputRank, int? classes)
    {
        if (session.InputMetadata.Count != 1 || !session.InputMetadata.TryGetValue("x", out var input) ||
            input.ElementType != typeof(float) || input.Dimensions.Length != 4 || input.Dimensions[1] != 3 ||
            session.OutputMetadata.Count != 1 || !session.OutputMetadata.TryGetValue("fetch_name_0", out var output) ||
            output.ElementType != typeof(float) || output.Dimensions.Length != outputRank ||
            (classes is not null && (input.Dimensions[2] != 48 || output.Dimensions[2] != classes)))
            throw new InvalidDataException("Bundled OCR model contract does not match its configuration.");
    }
    static IDisposableReadOnlyCollection<DisposableNamedOnnxValue> Run(InferenceSession session, DenseTensor<float> tensor, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var run = new RunOptions();
        using var registration = ct.Register(() => run.Terminate = true);
        try
        {
            var result = session.Run([NamedOnnxValue.CreateFromTensor("x", tensor)], session.OutputMetadata.Keys.ToArray(), run);
            if (ct.IsCancellationRequested) { result.Dispose(); ct.ThrowIfCancellationRequested(); }
            return result;
        }
        catch (OnnxRuntimeException) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }
    }
    static DenseTensor<float> ImageTensor(Mat image, int width, bool detection)
    {
        int imageWidth = image.Width, imageHeight = image.Height;
        int plane = width * imageHeight;
        var data = new float[plane * 3]; // right padding remains normalized neutral zero.
        var bytes = new byte[imageWidth * imageHeight * 3];
        Marshal.Copy(image.Data, bytes, 0, bytes.Length);
        double[] means = [.485, .456, .406], deviations = [.229, .224, .225];
        for (int y = 0; y < imageHeight; y++)
            for (int x = 0; x < imageWidth; x++)
                for (int channel = 0; channel < 3; channel++)
                {
                    byte pixel = bytes[(y * imageWidth + x) * 3 + channel];
                    data[channel * plane + y * width + x] = detection
                        ? (float)((pixel / 255d - means[channel]) / deviations[channel]) : pixel / 127.5f - 1;
                }
        return new(data, [1, 3, imageHeight, width]);
    }

    sealed record DetectedRegion(Point2f[] Quad, float Confidence);
    static List<DetectedRegion> Regions(Tensor<float> map, int sourceWidth, int sourceHeight, float regionThreshold, CancellationToken ct)
    {
        int height = map.Dimensions[2], width = map.Dimensions[3];
        var probabilities = map.ToArray();
        byte[] bitmap = probabilities.Select(p => (byte)(p > BitmapThreshold ? 255 : 0)).ToArray();
        using var binary = new Mat(height, width, MatType.CV_8UC1);
        Marshal.Copy(bitmap, 0, binary.Data, bitmap.Length);
        Cv2.FindContours(binary, out OpenCvSharp.Point[][] contours, out _, RetrievalModes.List, ContourApproximationModes.ApproxSimple);
        var result = new List<DetectedRegion>();
        foreach (var contour in contours.Take(3000))
        {
            ct.ThrowIfCancellationRequested();
            if (contour.Length < 3) continue;
            var rectangle = Cv2.MinAreaRect(contour);
            if (Math.Min(rectangle.Size.Width, rectangle.Size.Height) < 3) continue;
            var box = Order(rectangle.Points());
            float confidence = (float)Score(box, probabilities, width, height);
            if (confidence < regionThreshold) continue;
            double area = Math.Abs(Cv2.ContourArea(box));
            double perimeter = Cv2.ArcLength(box, true);
            if (perimeter <= 0 || area <= 0) continue;
            // DB unclip: polygon offset with round joins, followed by a new minimum-area rectangle.
            const double precision = 1024;
            var path = new Path64(box.Select(p => new Point64(p.X * precision, p.Y * precision)));
            var offset = new ClipperOffset();
            offset.AddPath(path, JoinType.Round, EndType.Polygon);
            var expanded = new Paths64();
            offset.Execute(area * 1.4 / perimeter * precision, expanded);
            if (expanded.Count != 1 || expanded[0].Count < 3) continue;
            var expandedRectangle = Cv2.MinAreaRect(expanded[0].Select(p => new Point2f((float)(p.X / precision), (float)(p.Y / precision))));
            if (Math.Min(expandedRectangle.Size.Width, expandedRectangle.Size.Height) < 5) continue;
            var native = Order(expandedRectangle.Points()).Select(p => new Point2f(
                Math.Clamp(p.X * sourceWidth / width, 0, sourceWidth - 1),
                Math.Clamp(p.Y * sourceHeight / height, 0, sourceHeight - 1))).ToArray();
            if (native.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y))) result.Add(new(native, confidence));
        }
        return result.OrderBy(q => q.Quad.Min(p => p.Y)).ThenBy(q => q.Quad.Min(p => p.X)).ToList();
    }
    static double Score(Point2f[] box, float[] probabilities, int width, int height)
    {
        int left = Math.Clamp((int)Math.Floor(box.Min(p => p.X)), 0, width - 1);
        int top = Math.Clamp((int)Math.Floor(box.Min(p => p.Y)), 0, height - 1);
        int right = Math.Clamp((int)Math.Ceiling(box.Max(p => p.X)), 0, width - 1);
        int bottom = Math.Clamp((int)Math.Ceiling(box.Max(p => p.Y)), 0, height - 1);
        using var mask = new Mat(bottom - top + 1, right - left + 1, MatType.CV_8UC1, Scalar.All(0));
        // Upstream casts coordinates relative to the mask origin to int32 (truncates, not rounds).
        Cv2.FillPoly(mask, [box.Select(p => new OpenCvSharp.Point((int)(p.X - left), (int)(p.Y - top))).ToArray()], Scalar.All(1));
        var bytes = new byte[mask.Width * mask.Height];
        Marshal.Copy(mask.Data, bytes, 0, bytes.Length);
        double sum = 0; int count = 0;
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
                if (bytes[(y - top) * mask.Width + x - left] != 0) { sum += probabilities[y * width + x]; count++; }
        return count == 0 ? 0 : sum / count;
    }
    static Point2f[] Order(Point2f[] points)
    {
        var x = points.OrderBy(p => p.X).ToArray();
        var left = x[..2].OrderBy(p => p.Y).ToArray();
        var right = x[2..].OrderBy(p => p.Y).ToArray();
        return [left[0], right[0], right[1], left[1]];
    }
    sealed class Crop(Mat pixels, Mat inverse, bool rotated) : IDisposable
    {
        internal Mat Pixels { get; } = pixels;
        internal OcrPoint Project(double x, double y, Rect monitor)
        {
            if (rotated) (x, y) = (Pixels.Height - y, x);
            double denominator = inverse.At<double>(2, 0) * x + inverse.At<double>(2, 1) * y + inverse.At<double>(2, 2);
            return new(monitor.Left + (inverse.At<double>(0, 0) * x + inverse.At<double>(0, 1) * y + inverse.At<double>(0, 2)) / denominator,
                monitor.Top + (inverse.At<double>(1, 0) * x + inverse.At<double>(1, 1) * y + inverse.At<double>(1, 2)) / denominator);
        }
        public void Dispose() { Pixels.Dispose(); inverse.Dispose(); }
    }
    static Crop Rectify(Mat image, Point2f[] quad)
    {
        static double Distance(Point2f a, Point2f b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        int width = Math.Max(1, (int)Math.Max(Distance(quad[0], quad[1]), Distance(quad[3], quad[2])));
        int height = Math.Max(1, (int)Math.Max(Distance(quad[0], quad[3]), Distance(quad[1], quad[2])));
        Point2f[] destination = [new(0, 0), new(width, 0), new(width, height), new(0, height)];
        using var transform = Cv2.GetPerspectiveTransform(quad, destination);
        var inverse = Cv2.GetPerspectiveTransform(destination, quad);
        var pixels = new Mat();
        try
        {
            Cv2.WarpPerspective(image, pixels, transform, new Size(width, height), InterpolationFlags.Cubic, BorderTypes.Replicate);
            bool rotated = height / (double)width >= 1.5;
            if (rotated) Cv2.Rotate(pixels, pixels, RotateFlags.Rotate90Counterclockwise);
            return new(pixels, inverse, rotated);
        }
        catch { pixels.Dispose(); inverse.Dispose(); throw; }
    }
    sealed record Emission(string Text, int Start, int First, int Last, float Confidence);
    static List<Emission> Decode(Tensor<float> output, string[] classes)
    {
        if (output.Dimensions.Length != 3 || output.Dimensions[0] != 1 || output.Dimensions[2] != classes.Length)
            throw new InvalidDataException("Unexpected recognizer class probabilities.");
        var data = output.ToArray();
        var result = new List<Emission>();
        int previous = -1, sourceStart = 0;
        for (int step = 0; step < output.Dimensions[1]; step++)
        {
            int selected = 0; float confidence = data[step * classes.Length];
            for (int index = 1; index < classes.Length; index++)
                if (data[step * classes.Length + index] > confidence) { selected = index; confidence = data[step * classes.Length + index]; }
            if (selected != 0 && selected != previous)
            {
                string text = classes[selected];
                result.Add(new(text, sourceStart, step, step, confidence));
                sourceStart += text.Length;
            }
            else if (selected != 0 && result.Count > 0)
                result[^1] = result[^1] with { Last = step };
            previous = selected; // blank resets repeated-letter collapse.
        }
        return result;
    }
    static OcrCharacter[] Characters(List<Emission> emissions, int steps, int tensorWidth, int validWidth, Crop crop, Rect monitor)
    {
        var characters = new List<OcrCharacter>();
        var ink = ReliableInk(crop.Pixels);
        int cropWidth = crop.Pixels.Width, cropHeight = crop.Pixels.Height;
        double[] boundaries = new double[emissions.Count + 1];
        for (int index = 0; index < emissions.Count; index++)
        {
            var emission = emissions[index];
            double center = (emission.First + emission.Last + 1) / 2d;
            double left = index == 0 ? Math.Max(0, emission.First - .5) :
                ((emissions[index - 1].First + emissions[index - 1].Last + 1) / 2d + center) / 2;
            double right = index == emissions.Count - 1 ? emission.Last + 1.5 :
                (center + (emissions[index + 1].First + emissions[index + 1].Last + 1) / 2d) / 2;
            left = Math.Clamp(left * tensorWidth / steps, 0, validWidth) * crop.Pixels.Width / validWidth;
            right = Math.Clamp(right * tensorWidth / steps, 0, validWidth) * crop.Pixels.Width / validWidth;
            boundaries[index] = left;
            boundaries[index + 1] = right;
        }
        if (ink is not null)
        {
            // A clean vertical gap is physical evidence for an adjacent boundary. Search
            // locally around the CTC midpoint; texture/low contrast never reaches this path.
            var columns = new int[cropWidth];
            for (int y = 0; y < cropHeight; y++)
                for (int x = 0; x < columns.Length; x++)
                    if (ink[y * columns.Length + x]) columns[x]++;
            for (int index = 1; index < boundaries.Length - 1; index++)
            {
                int radius = Math.Max(1, cropHeight / 4);
                int first = Math.Max((int)Math.Ceiling(boundaries[index - 1] + 1), (int)Math.Floor(boundaries[index]) - radius);
                int last = Math.Min((int)Math.Floor(boundaries[index + 1] - 1), (int)Math.Ceiling(boundaries[index]) + radius);
                int best = -1;
                for (int x = Math.Max(0, first); x <= Math.Min(columns.Length - 1, last); x++)
                    if (columns[x] == 0 && (best < 0 || Math.Abs(x + .5 - boundaries[index]) < Math.Abs(best + .5 - boundaries[index]))) best = x;
                if (best >= 0) boundaries[index] = best + .5;
            }
            // Extend a clipped outer glyph only to its neighboring quiet gap.
            // Detector padding can also contain an icon: never absorb the whole crop.
            int start = Math.Clamp((int)Math.Floor(boundaries[0]), 0, cropWidth - 1);
            int limit = Math.Max(0, start - cropHeight / 2);
            int quiet = 0;
            for (int x = start; x >= limit; x--)
            {
                quiet = columns[x] == 0 ? quiet + 1 : 0;
                boundaries[0] = x;
                if (quiet >= 2) break;
            }
            int end = Math.Clamp((int)Math.Ceiling(boundaries[^1]), 0, cropWidth - 1);
            limit = Math.Min(cropWidth - 1, end + cropHeight / 2);
            quiet = 0;
            for (int x = end; x <= limit; x++)
            {
                quiet = columns[x] == 0 ? quiet + 1 : 0;
                boundaries[^1] = x + 1;
                if (quiet >= 2) break;
            }
            for (int index = 0; index < emissions.Count; index++)
            {
                if (index == 0 || index == emissions.Count - 1 || !string.IsNullOrWhiteSpace(emissions[index].Text)) continue;
                double center = (boundaries[index] + boundaries[index + 1]) / 2;
                int first = Math.Max(1, (int)Math.Floor(center - cropHeight / 2d));
                int last = Math.Min(cropWidth - 1, (int)Math.Ceiling(center + cropHeight / 2d));
                int bestLeft = -1, bestRight = -1;
                double bestScore = double.NegativeInfinity;
                for (int x = first; x < last; x++)
                {
                    if (columns[x] != 0) continue;
                    int left = x;
                    while (x < last && columns[x] == 0) x++;
                    int right = x;
                    // Word gaps are wider than internal letter gaps. Distance breaks
                    // ties without trusting CTC blank ownership as glyph geometry.
                    double score = right - left - Math.Abs((left + right) / 2d - center) * .25;
                    if (score > bestScore && left > boundaries[index - 1] && right < boundaries[index + 2])
                    { bestScore = score; bestLeft = left; bestRight = right; }
                }
                if (bestRight - bestLeft >= 2)
                { boundaries[index] = bestLeft; boundaries[index + 1] = bestRight; }
            }
        }
        double textTop = 0, textBottom = cropHeight;
        if (ink is not null)
        {
            int minY = cropHeight, maxY = -1;
            // The recognizer can emit a final narrow character beyond its last
            // ink column. Use reliable neighboring text height for that empty
            // slice; detector padding (or an adjacent icon) is not glyph height.
            for (int y = 0; y < cropHeight; y++)
                for (int x = Math.Max(0, (int)Math.Ceiling(boundaries[0])); x < Math.Min(cropWidth, (int)Math.Ceiling(boundaries[^1])); x++)
                    if (ink[y * cropWidth + x]) { minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
            if (maxY >= minY) { textTop = minY; textBottom = maxY + 1; }
        }
        for (int index = 0; index < emissions.Count; index++)
        {
            var emission = emissions[index];
            double left = boundaries[index], right = boundaries[index + 1];
            double top = textTop, bottom = textBottom;
            if (ink is not null && !string.IsNullOrWhiteSpace(emission.Text))
            {
                int minX = cropWidth, minY = cropHeight, maxX = -1, maxY = -1;
                for (int y = 0; y < cropHeight; y++)
                    for (int x = Math.Max(0, (int)Math.Ceiling(left)); x < Math.Min(cropWidth, (int)Math.Ceiling(right)); x++)
                        if (ink[y * crop.Pixels.Width + x])
                        { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
                if (maxX >= minX && maxY >= minY)
                { left = minX; right = maxX + 1; top = minY; bottom = maxY + 1; }
            }
            characters.Add(new(emission.Text, emission.Start, emission.First, emission.Confidence,
                [crop.Project(left, top, monitor), crop.Project(right, top, monitor),
                 crop.Project(right, bottom, monitor), crop.Project(left, bottom, monitor)]));
        }
        return characters.ToArray();
    }
    static bool[]? ReliableInk(Mat pixels)
    {
        using var gray = new Mat();
        Cv2.CvtColor(pixels, gray, ColorConversionCodes.BGR2GRAY);
        int width = gray.Width, height = gray.Height;
        var values = new byte[width * height];
        Marshal.Copy(gray.Data, values, 0, values.Length);
        // The padding surrounding a rectified text line must describe one quiet
        // background. A noisy/gradient edge or weak foreground keeps CTC geometry.
        var border = new List<int>();
        for (int x = 0; x < width; x++) { border.Add(values[x]); border.Add(values[(height - 1) * width + x]); }
        for (int y = 1; y < height - 1; y++) { border.Add(values[y * width]); border.Add(values[y * width + width - 1]); }
        border.Sort();
        int background = border[border.Count / 2];
        var deviations = border.Select(v => Math.Abs(v - background)).Order().ToArray();
        if (deviations[(int)(deviations.Length * .9)] > 12) return null;
        var contrast = values.Select(v => Math.Abs(v - background)).Order().ToArray();
        if (contrast[(int)(contrast.Length * .9)] < 48) return null;
        var ink = values.Select(v => Math.Abs(v - background) >= 32).ToArray();
        int count = ink.Count(v => v);
        return count >= values.Length * .02 && count <= values.Length * .5 ? ink : null;
    }
    static Rect Bounds(IEnumerable<OcrPoint> points, Rect monitor)
    {
        var corners = points.ToArray();
        if (corners.Length == 0) return new();
        return new(Math.Clamp((int)Math.Floor(corners.Min(p => p.X)), monitor.Left, monitor.Right),
            Math.Clamp((int)Math.Floor(corners.Min(p => p.Y)), monitor.Top, monitor.Bottom),
            Math.Clamp((int)Math.Ceiling(corners.Max(p => p.X)), monitor.Left, monitor.Right),
            Math.Clamp((int)Math.Ceiling(corners.Max(p => p.Y)), monitor.Top, monitor.Bottom));
    }
}
