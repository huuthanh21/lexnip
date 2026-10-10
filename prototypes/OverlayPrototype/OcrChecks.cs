using System.Diagnostics;
using static Lexnip.OverlayPrototype.Native;

namespace Lexnip.OverlayPrototype;

internal static class OcrChecks
{
    static int count;
    static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + description);
        count++; Evidence.Write("ocr-check-pass", description);
    }
    internal static Task<int> RunAsync()
    {
        try
        {
            SetThreadDpiAwarenessContext(-4);
            ReconstructionChecks();
            var ocr = new MonitorOcr();
            Check(ocr.Identity.StartsWith("Lexnip.Prototype_"), "real process has Lexnip package identity");
            Check(ocr.Languages.Contains("en-", StringComparison.OrdinalIgnoreCase) && ocr.MaximumDimension > 0, "English engine and real image limit available");
            GetCursorPos(out var cursor); var monitor = MonitorBounds(cursor);
            using var fixture = new LiveFixture(monitor) { OcrText = "Harbor lamps flickered in the rain.\nA weary detective watched the empty street." };
            fixture.ChangeColor(0x00FFFFFF);
            using var host = new OverlayHost(ocr); host.Start();
            var point = new Point(monitor.Right - 20, monitor.Bottom - 20);
            SendMessage(host.Hwnd, OverlayHost.ActivateMessage, point.X, point.Y);
            WaitForSnapshot(host);
            var snapshot = host.Snapshot!;
            var dpi = GetDpiForWindow(host.Hwnd);
            Check(snapshot.ImageWidth <= ocr.MaximumDimension && snapshot.ImageHeight <= ocr.MaximumDimension, "monitor capture respects reported OCR dimensions");
            Check(snapshot.Words.Any(w => w.Text.Contains("Harbor", StringComparison.OrdinalIgnoreCase)), "real OCR recognizes own-process fixture under header position");
            Check(snapshot.Words.Any(w => w.Text.Contains("courtyard", StringComparison.OrdinalIgnoreCase)), "real OCR recognizes fixture under context panel position");
            Check(!snapshot.Words.Any(w => w.Text.Contains("Lexnip", StringComparison.OrdinalIgnoreCase) || w.Text.Contains("prototype", StringComparison.OrdinalIgnoreCase)), "Lexnip UI excluded from initial capture");
            var word = snapshot.Words.First(w => w.Text.Contains("detective", StringComparison.OrdinalIgnoreCase));
            var context = snapshot.Context(word);
            Check(context.Sentence.Contains("detective") && context.Block.Contains("Harbor") && !context.Block.Contains("courtyard"), "real OCR reconstructs nearby paragraph without distant block");
            Check(word.Bounds.Left >= monitor.Left && word.Bounds.Right <= monitor.Right && word.Bounds.Top >= monitor.Top && word.Bounds.Bottom <= monitor.Bottom, "real word rectangle maps into physical monitor");
            int hit = Array.FindIndex(host.Words, w => w.Contains("Volition", StringComparison.OrdinalIgnoreCase));
            Check(hit >= 0, "fixture provides recognized target outside diagnostic panels");
            var target = host.Targets[hit];
            SendMessage(host.Hwnd, OverlayHost.SelectMessage, monitor.Left + target.Left + target.Width / 2, monitor.Top + target.Top + target.Height / 2);
            Check(host.Selected == hit && ReferenceEquals(snapshot, host.Snapshot), "captured word-center click selects word without recapture");
            SendMessage(host.Hwnd, OverlayHost.SelectMessage, monitor.Left + target.Left, monitor.Top + target.Top);
            Check(host.Selected == hit, "captured word top-left edge maps to same target");
            SendMessage(host.Hwnd, OverlayHost.SelectMessage, point.X, point.Y);
            Check(ReferenceEquals(snapshot, host.Snapshot) && host.Generation == 1 && host.CaptureCount == 1, "word and blank clicks reuse exact snapshot with one capture");
            SendMessage(host.Hwnd, OverlayHost.ActivateMessage, point.X, point.Y);
            WaitForSnapshot(host);
            Check(host.Generation == 2 && host.CaptureCount == 2 && !ReferenceEquals(snapshot, host.Snapshot), "explicit refresh alone produces one fresh capture/OCR snapshot");
            Check(!host.Snapshot!.Words.Any(w => w.Text.Contains("Lexnip", StringComparison.OrdinalIgnoreCase) || w.Text.Contains("prototype", StringComparison.OrdinalIgnoreCase)), "visible overlay excluded from refreshed capture");
            Evidence.Write("ocr-fixture-timing", $"initial capture={snapshot.CaptureMs:F1}ms; OCR={snapshot.OcrMs:F1}ms; total={snapshot.TotalMs:F1}ms; refresh capture={host.Snapshot.CaptureMs:F1}ms; OCR={host.Snapshot.OcrMs:F1}ms; total={host.Snapshot.TotalMs:F1}ms; desktop={monitor.Width}x{monitor.Height}; dpi={GetDpiForWindow(host.Hwnd)}");
            SendMessage(host.Hwnd, OverlayHost.CaptureHideMessage, host.Generation, 0);
            Windows.Graphics.Imaging.SoftwareBitmap reduced;
            try { reduced = MonitorOcr.Capture(monitor, 1280); }
            finally { SendMessage(host.Hwnd, OverlayHost.CaptureRestoreMessage, host.Generation, 0); }
            using (reduced)
            {
                var resized = ocr.RecognizeAsync(reduced, monitor, 0, Stopwatch.StartNew()).GetAwaiter().GetResult();
                var resizedWord = resized.Words.First(w => w.Text.Contains("Volition", StringComparison.OrdinalIgnoreCase));
                var original = snapshot.Words.First(w => w.Text.Contains("Volition", StringComparison.OrdinalIgnoreCase));
                Check(resized.ImageWidth == 1280 && Math.Abs(resizedWord.Bounds.Left - original.Bounds.Left) <= 8 && Math.Abs(resizedWord.Bounds.Top - original.Bounds.Top) <= 8, "real downscaled capture/OCR maps target back to original physical position");
            }
            SendMessage(host.Hwnd, OverlayHost.ActivateMessage, point.X, point.Y);
            SendMessage(host.Hwnd, OverlayHost.DismissMessage, 0, 0);
            Thread.Sleep(1200);
            Check(!IsWindowVisible(host.Hwnd) && host.Snapshot == null, "Esc while loading cannot reopen display with a late result");
            host.Dispose(); Check(host.HooksRemoved && !IsWindow(host.Hwnd), "OCR Quit removes real hooks/window");
            var summary = $"PASS {count} OCR assertions.\nIdentity={ocr.Identity}; languages={ocr.Languages}; maximumDimension={ocr.MaximumDimension}\nMonitor={monitor.Width}x{monitor.Height}; image={snapshot.ImageWidth}x{snapshot.ImageHeight}; dpi={dpi}\nInitial capture={snapshot.CaptureMs:F1}ms; OCR={snapshot.OcrMs:F1}ms; total={snapshot.TotalMs:F1}ms. Actual game acceptance pending.\n";
            File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Evidence.Path)!, "ocr-checks.txt"), summary);
            Evidence.Write("ocr-agent-result", summary.Trim());
            return Task.FromResult(0);
        }
        catch (Exception e) { File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "ocr-checks.txt"), e.ToString()); Evidence.Write("ocr-agent-result", e.ToString()); return Task.FromResult(1); }
    }
    static void WaitForSnapshot(OverlayHost host)
    {
        var watch = Stopwatch.StartNew();
        while (host.Snapshot == null && watch.Elapsed < TimeSpan.FromSeconds(15)) Thread.Sleep(25);
        Check(host.Snapshot != null, "capture/OCR completes within diagnostic timeout");
    }
    static void ReconstructionChecks()
    {
        CapturedLine Line(string text, int top, int left = 0) => new(text.Split(' ').Select((w, i) => new CapturedWord(w, new Rect(left + i * 100, top, left + i * 100 + 90, top + 24))).ToArray());
        var lines = new[] { Line("Harbor lamps flickered. A weary", 0), Line("detective watched the street.", 32), Line("Other panel text.", 140), Line("1. Leave now.", 172) };
        var s = new OcrSnapshot(lines, 1000, 1000, 0, 0, 0);
        var c = s.Context(lines[1].Words[0]);
        Check(c.Sentence == "A weary detective watched the street.", "sentence crosses wrapped lines and excludes previous sentence");
        Check(c.Block == "Harbor lamps flickered. A weary detective watched the street.", "nearby block includes same paragraph only");
        Check(!c.BlockFallback, "clear punctuation does not fall back");
        var fragment = Line("Visible fragment has no punctuation", 0);
        var f = new OcrSnapshot([fragment], 1, 1, 0, 0, 0).Context(fragment.Words[1]);
        Check(f.BlockFallback && f.Sentence == f.Block, "unclear punctuation uses captured block without invented ending");
        var abbreviated = Line("Dr. Kim arrived. He left!", 0);
        Check(new OcrSnapshot([abbreviated], 1, 1, 0, 0, 0).Context(abbreviated.Words[1]).Sentence == "Dr. Kim arrived.", "common abbreviation is not a sentence boundary");
        Check(s.Context(lines[3].Words[1]).Block == "1. Leave now.", "numbered response starts a distinct block");
        var columns = new[] { Line("Left column.", 0), Line("Right column.", 32, 900) };
        Check(new OcrSnapshot(columns, 1, 1, 0, 0, 0).Context(columns[0].Words[0]).Block == "Left column.", "separate columns do not become context");
        foreach (var dpi in new[] { 96, 120, 144, 192 })
        {
            var monitor = new Rect(-3840, -200, 0, 1960);
            var image = MonitorOcr.ImageSize(monitor, 2048);
            var r = OcrSnapshot.Map(new Windows.Foundation.Rect(100, 80, 50, 20), monitor, image.Width, image.Height);
            Check(r.Left == -3653 && r.Right == -3558 && r.Top == -50 && r.Bottom == -12, $"resized bounds preserve negative origin at {dpi} DPI without extra DPI multiplier");
            Check(r.Contains(new Point(r.Left, r.Top)) && !r.Contains(new Point(r.Right, r.Bottom)), "mapped hit rectangle respects edges");
        }
        Check(MonitorOcr.ImageSize(new Rect(0, 0, 2160, 3840), 2048) == (1152, 2048), "portrait capture scales both axes within OCR limit");
    }
}
