using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.ApplicationModel;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

internal sealed class MonitorOcr
{
    readonly OcrEngine engine;
    internal string Identity { get; }
    internal int MaximumDimension { get; }
    internal string Languages { get; }
    internal MonitorOcr()
    {
        try { Identity = Package.Current.Id.FullName; }
        catch (Exception e) { throw new InvalidOperationException("Windows OCR needs package identity. Start Lexnip through Run.cmd to register its identity.", e); }
        Languages = string.Join(", ", OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag));
        MaximumDimension = (int)OcrEngine.MaxImageDimension;
        var english = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag == "en-US") ??
            OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("en-", StringComparison.OrdinalIgnoreCase));
        engine = english == null ? throw new InvalidOperationException("English Windows OCR is missing. Install English language OCR in Windows Settings > Time & language > Language & region. Installed OCR: " + Languages)
            : OcrEngine.TryCreateFromLanguage(new Language(english.LanguageTag)) ?? throw new InvalidOperationException("Cannot create English Windows OCR engine.");
        Evidence.Write("ocr-prerequisites", $"identity={Identity}; languages={Languages}; chosen={english.LanguageTag}; maxImageDimension={MaximumDimension}");
    }
    internal static (int Width, int Height) ImageSize(Rect monitor, int max)
    {
        // Larger glyphs improve small-text recognition; keep both dimensions within the engine limit.
        double ratio = Math.Min(2, (double)max / Math.Max(monitor.Width, monitor.Height));
        return (Math.Max(1, (int)Math.Floor(monitor.Width * ratio)), Math.Max(1, (int)Math.Floor(monitor.Height * ratio)));
    }
    internal static SoftwareBitmap Capture(Rect monitor, int maximum)
        => Capture(monitor, maximum, out _);
    internal static SoftwareBitmap Capture(Rect monitor, int maximum, out CapturedDesktop captured)
    {
        var size = ImageSize(monitor, maximum);
        var desktop = GetDC(0); Require(desktop != 0, "desktop DC");
        nint dc = 0, bitmap = 0, old = 0, scaledDc = 0, scaledBitmap = 0, scaledOld = 0;
        try
        {
            dc = CreateCompatibleDC(desktop); Require(dc != 0, "capture DC");
            var info = new BitmapInfo { Size = 40, Width = monitor.Width, Height = -monitor.Height, Planes = 1, BitCount = 32 };
            bitmap = CreateDIBSection(desktop, ref info, 0, out var bits, 0, 0); Require(bitmap != 0, "capture DIB");
            old = SelectObject(dc, bitmap);
            Require(StretchBlt(dc, 0, 0, monitor.Width, monitor.Height, desktop, monitor.Left, monitor.Top, monitor.Width, monitor.Height, 0x40CC0020), "monitor StretchBlt");
            Require(GdiFlush(), "capture GDI flush before CPU readback");
            var original = new byte[checked(monitor.Width * monitor.Height * 4)];
            Marshal.Copy(bits, original, 0, original.Length);
            captured = new(original, monitor.Width, monitor.Height);
            if (size.Width == monitor.Width && size.Height == monitor.Height)
                return SoftwareBitmap.CreateCopyFromBuffer(original.AsBuffer(), BitmapPixelFormat.Bgra8, size.Width, size.Height, BitmapAlphaMode.Ignore);
            // Keep the selection backdrop at native resolution while scaling only the OCR input.
            scaledDc = CreateCompatibleDC(desktop); Require(scaledDc != 0, "scaled capture DC");
            info.Width = size.Width; info.Height = -size.Height;
            scaledBitmap = CreateDIBSection(desktop, ref info, 0, out var scaledBits, 0, 0); Require(scaledBitmap != 0, "scaled capture DIB");
            scaledOld = SelectObject(scaledDc, scaledBitmap);
            SetStretchBltMode(scaledDc, 4); // HALFTONE for enlargement or size-limit downsampling.
            Require(StretchBlt(scaledDc, 0, 0, size.Width, size.Height, dc, 0, 0, monitor.Width, monitor.Height, 0x00CC0020), "OCR rescale");
            Require(GdiFlush(), "scaled capture flush");
            var bytes = new byte[checked(size.Width * size.Height * 4)];
            Marshal.Copy(scaledBits, bytes, 0, bytes.Length);
            return SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(), BitmapPixelFormat.Bgra8, size.Width, size.Height, BitmapAlphaMode.Ignore);
        }
        finally
        {
            if (scaledOld != 0) SelectObject(scaledDc, scaledOld);
            if (scaledBitmap != 0) DeleteObject(scaledBitmap);
            if (scaledDc != 0) DeleteDC(scaledDc);
            if (old != 0) SelectObject(dc, old);
            if (bitmap != 0) DeleteObject(bitmap);
            if (dc != 0) DeleteDC(dc);
            ReleaseDC(0, desktop);
        }
    }
    internal async Task<OcrSnapshot> RecognizeAsync(SoftwareBitmap bitmap, Rect monitor, double captureMs, Stopwatch total)
    {
        var watch = Stopwatch.StartNew();
        var result = await engine.RecognizeAsync(bitmap);
        watch.Stop();
        if (result.TextAngle is double angle && Math.Abs(angle) > 2)
            throw new InvalidOperationException($"Rotated OCR text ({angle:F1} degrees) is outside the supported horizontal dialogue; capture again on horizontal dialogue.");
        var lines = result.Lines.Where(l => l.Words.Count > 0).Select(l => new CapturedLine(l.Words.Select(w => new CapturedWord(w.Text, OcrSnapshot.Map(w.BoundingRect, monitor, bitmap.PixelWidth, bitmap.PixelHeight))).ToArray())).ToArray();
        return new(lines, bitmap.PixelWidth, bitmap.PixelHeight, captureMs, watch.Elapsed.TotalMilliseconds, total.Elapsed.TotalMilliseconds);
    }
}
