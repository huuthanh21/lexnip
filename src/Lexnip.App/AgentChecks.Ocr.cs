using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    internal static async Task<int> RunOcrOnlyAsync()
    {
        try
        {
            RunOcrChecks();
            await RunCompoundOcrChecksAsync();
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "ocr-checks.txt"), assertions);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ocr-checks.txt"), "FAIL " + error.Message);
            return 1;
        }
    }

    static async Task RunCompoundOcrChecksAsync()
    {
        // The exact token shapes and coordinates returned by Windows OCR on the reported image.
        var compound = new CapturedLine([new("text/paragraph/sentence", new(539, 99, 693, 113))]);
        var path = new CapturedLine([new("src/Lexnip.App/Platform/MonitorOcr.cs", new(63, 549, 306, 563))]);
        var snapshot = new OcrSnapshot([compound, path], 862, 672, 0, 0, 0);
        var capture = new TestCapture(snapshot); var provider = new TestProvider();
        using var controller = new LookupController(capture, provider);
        await controller.ActivateAsync(new(800, 500));
        foreach (var (word, point, source) in new[]
        {
            ("text", new Point(550, 106), compound.Text),
            ("paragraph", new Point(590, 106), compound.Text),
            ("sentence", new Point(660, 106), compound.Text),
            ("Platform", new Point(201, 556), path.Text),
            ("MonitorOcr", new Point(258, 556), path.Text)
        })
        {
            await controller.SelectAsync(point);
            Check(controller.State.Context?.Word == word && controller.State.Context.Text == source &&
                source.Substring(controller.State.Context.TargetStart, word.Length) == word && capture.Count == 1 &&
                ReferenceEquals(controller.State.SelectedTarget, snapshot.SelectionTarget(point)),
                $"compound OCR token exposes {word} at its on-screen position and retains its exact source context");
        }
        await controller.ActivateAsync(new(201, 556));
        Check(controller.State.Mode == LookupMode.Direct && controller.State.Context?.Word == "Platform" &&
            ReferenceEquals(controller.State.SelectedTarget, snapshot.SelectionTarget(new(201, 556))),
            "direct lookup selects a complete word inside an OCR path token");
        var backdrop = new SelectionBackdrop(snapshot, new(0, 0, 862, 672), 1);
        Check(backdrop.Containers.Length == 2, "compound-only OCR groups receive selection containers");
        var repeats = new CapturedLine([new("word/word.word", new(-200, -40, -80, -20))]);
        var repeatSnapshot = new OcrSnapshot([repeats], 300, 100, 0, 0, 0);
        Check(repeatSnapshot.LookupTargets.Select(t => repeatSnapshot.Context(t).TargetStart).SequenceEqual([0, 5, 10]) &&
            repeatSnapshot.LookupTargets.All(t => t.Bounds.Left >= -200 && t.Bounds.Right <= -80 && t.Bounds.Top == -40) &&
            ReferenceEquals(repeatSnapshot.LookupTargets, repeatSnapshot.LookupTargets),
            "compound targets retain repeated occurrence offsets, negative coordinates and stable cached hit boxes");
        var mixed = new OcrSnapshot([new([new("don't/well-known", new(0, 0, 180, 20)),
            new(@"folder_name\file.cs", new(190, 0, 370, 20)), new("42/日本語", new(380, 0, 480, 20))])], 500, 100, 0, 0, 0);
        Check(mixed.LookupTargets.Select(t => t.Text).SequenceEqual(["don't", "well-known", "folder", "name", "file", "cs"]),
            "compound selection preserves contractions and hyphens, supports Windows paths and excludes numeric/non-English tokens");
    }

    internal static void RunOcrChecks()
    {
        RunTensorChecks();
        RunExecutionPolicyChecks();
        Check(MonitorOcr.ImageSize(new(0, 0, 2560, 1440), 10000) == (5120, 2880) &&
            MonitorOcr.ImageSize(new(0, 0, 1440, 2560), 10000) == (2880, 5120),
            "OCR enlarges landscape and portrait captures to twice their native dimensions");
        Check(MonitorOcr.ImageSize(new(0, 0, 6000, 3375), 10000) == (10000, 5625) &&
            MonitorOcr.ImageSize(new(0, 0, 12000, 6750), 10000) == (10000, 5625),
            "OCR caps enlargement and downsamples oversized captures within the engine limit");
        Check(MonitorOcr.ImageSize(new(0, 0, 2560, 1440), 2600) == (2600, 1462) &&
            MonitorOcr.ImageSize(new(0, 0, 10000, 7000), 10000) == (10000, 7000),
            "OCR preserves aspect ratio with fractional scaling and handles captures already at the limit");
        var monitor = new Rect(-2560, -100, 0, 1340);
        var mapped = OcrSnapshot.Map(new Windows.Foundation.Rect(200.5, 80.5, 100.25, 30.25), monitor, 5120, 2880);
        Check(mapped.Left == -2460 && mapped.Top == -60 && mapped.Right == -2409 && mapped.Bottom == -44,
            "enlarged OCR word bounds map back to native monitor coordinates with outward rounding and negative origins");
        var capped = MonitorOcr.ImageSize(monitor, 2600);
        var whole = OcrSnapshot.Map(new Windows.Foundation.Rect(0, 0, capped.Width, capped.Height), monitor, capped.Width, capped.Height);
        Check(whole.Left == monitor.Left && whole.Top == monitor.Top && whole.Right == monitor.Right && whole.Bottom == monitor.Bottom,
            "capped OCR coordinates cover the original monitor without changing selection geometry");
    }
}
