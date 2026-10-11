using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    internal static void RunOcrChecks()
    {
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
