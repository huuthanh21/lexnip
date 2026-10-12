using System.Runtime.InteropServices;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

// Compose the captured desktop once. Word highlights only tint a small patch,
// preserving original glyphs rather than replacing them with OCR text.
internal sealed class SelectionBackdrop
{
    readonly byte[] pixels;
    readonly int width, height;
    internal Rect[] Containers { get; }
    internal SelectionBackdrop(OcrSnapshot snapshot, Rect monitor, double scale)
    {
        width = monitor.Width; height = monitor.Height;
        pixels = new byte[checked(width * height * 4)];
        var original = snapshot.Desktop;
        if (original is not null && (original.Width != width || original.Height != height))
            throw new InvalidOperationException("Selection capture dimensions differ from the monitor.");
        for (int i = 0; i < pixels.Length; i += 4)
        {
            for (int c = 0; c < 3; c++) pixels[i + c] = original is null ? (byte)24 : (byte)(original.Pixels[i + c] * .42);
        }
        int padding = Math.Max(4, (int)Math.Round(6 * scale));
        var selectableSources = snapshot.LookupTargets.Select(w => w.SourceWord ?? w).ToHashSet();
        Containers = snapshot.Blocks.Where(b => b.SelectMany(l => l.Words).Any(selectableSources.Contains))
            .Select(b => new Rect(
                Math.Max(0, b.Min(l => l.Bounds.Left) - monitor.Left - padding),
                Math.Max(0, b.Min(l => l.Bounds.Top) - monitor.Top - padding),
                Math.Min(width, b.Max(l => l.Bounds.Right) - monitor.Left + padding),
                Math.Min(height, b.Max(l => l.Bounds.Bottom) - monitor.Top + padding))).ToArray();
        foreach (var box in Containers)
            for (int y = box.Top; y < box.Bottom; y++)
                for (int x = box.Left; x < box.Right; x++)
                {
                    if (!InsideRounded(box, x, y, padding)) continue;
                    int i = (y * width + x) * 4;
                    for (int c = 0; c < 3; c++)
                        pixels[i + c] = original is null ? (byte)40 : (byte)(original.Pixels[i + c] * .94 + 10);
                }
    }
    static bool InsideRounded(Rect box, int x, int y, int radius)
    {
        radius = Math.Min(radius, Math.Min(box.Width, box.Height) / 2);
        double cx = Math.Clamp(x + .5, box.Left + radius, box.Right - radius);
        double cy = Math.Clamp(y + .5, box.Top + radius, box.Bottom - radius);
        return (x + .5 - cx) * (x + .5 - cx) + (y + .5 - cy) * (y + .5 - cy) <= radius * radius;
    }
    internal void Draw(nint dc) => DrawPixels(dc, pixels, new(0, 0, width, height));
    internal void Highlight(nint dc, Rect word) => Highlight(dc, pixels, width, height, word);
    internal static void Highlight(nint dc, CapturedDesktop desktop, Rect word) =>
        Highlight(dc, desktop.Pixels, desktop.Width, desktop.Height, word);
    static void Highlight(nint dc, byte[] pixels, int width, int height, Rect word)
    {
        var box = new Rect(Math.Max(0, word.Left - 2), Math.Max(0, word.Top - 2), Math.Min(width, word.Right + 2), Math.Min(height, word.Bottom + 2));
        if (box.Width <= 0 || box.Height <= 0) return;
        var patch = new byte[checked(box.Width * box.Height * 4)];
        for (int y = box.Top; y < box.Bottom; y++)
            for (int x = box.Left; x < box.Right; x++)
            {
                int source = (y * width + x) * 4, dest = ((y - box.Top) * box.Width + x - box.Left) * 4;
                bool tint = InsideRounded(box, x, y, 3);
                // Translucent warm yellow, including over the original glyph pixels.
                patch[dest] = tint ? (byte)(pixels[source] * .72 + 32 * .28) : pixels[source];
                patch[dest + 1] = tint ? (byte)(pixels[source + 1] * .72 + 210 * .28) : pixels[source + 1];
                patch[dest + 2] = tint ? (byte)(pixels[source + 2] * .72 + 245 * .28) : pixels[source + 2];
            }
        DrawPixels(dc, patch, box);
    }
    static void DrawPixels(nint dc, byte[] image, Rect area)
    {
        var info = new BitmapInfo { Size = 40, Width = area.Width, Height = -area.Height, Planes = 1, BitCount = 32 };
        Require(StretchDIBits(dc, area.Left, area.Top, area.Width, area.Height, 0, 0, area.Width, area.Height, image, ref info, 0, 0x00CC0020) > 0, "selection backdrop");
    }
    [DllImport("gdi32.dll")] static extern int StretchDIBits(nint dc, int x, int y, int width, int height,
        int sourceX, int sourceY, int sourceWidth, int sourceHeight, byte[] bits, ref BitmapInfo info, uint usage, uint operation);
}
