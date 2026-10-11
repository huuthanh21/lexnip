using System.Diagnostics;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Lexnip.App.Platform;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    // Explicit file replay only; normal captures never persist recognized text.
    internal static async Task<int> RunOcrImageAsync(string imagePath, string reportPath)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));
            using var stream = await file.OpenReadAsync();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var ocr = new MonitorOcr();
            var monitor = new Native.Rect(0, 0, (int)decoder.PixelWidth, (int)decoder.PixelHeight);
            var size = MonitorOcr.ImageSize(monitor, ocr.MaximumDimension);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
                new BitmapTransform { ScaledWidth = (uint)size.Width, ScaledHeight = (uint)size.Height, InterpolationMode = BitmapInterpolationMode.Fant },
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var snapshot = await ocr.RecognizeAsync(bitmap, monitor, 0, Stopwatch.StartNew());
            var report = snapshot.Lines.Select(l => string.Join(" | ", l.Words.Select(w =>
                $"{w.Text} [{w.Bounds.Left},{w.Bounds.Top},{w.Bounds.Right},{w.Bounds.Bottom}] selectable={LookupController.IsLookupTarget(w.Text)}")));
            File.WriteAllLines(reportPath, report.Concat(["LOOKUP TARGETS"]).Concat(snapshot.LookupTargets.Select(w =>
                $"{OcrSnapshot.CleanWord(w.Text)} [{w.Bounds.Left},{w.Bounds.Top},{w.Bounds.Right},{w.Bounds.Bottom}] selectable=True")));
            return 0;
        }
        catch (Exception error) { File.WriteAllText(reportPath, "FAIL " + error.Message); return 1; }
    }
}
