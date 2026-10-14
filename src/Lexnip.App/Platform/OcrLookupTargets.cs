using System.Text.RegularExpressions;
using Vortice.DirectWrite;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

// Keep engine tokens intact for context/grouping, and expose their English components for hit testing.
internal static class OcrLookupTargets
{
    internal static CapturedWord[] Create(CapturedLine[] lines)
    {
        var targets = new List<CapturedWord>();
        foreach (var source in lines.SelectMany(l => l.Words))
        {
            // Alignment supplies the physical English span even when only leading or
            // trailing punctuation is removed. Keep the complete token for context.
            if (source.Alignment is null && OcrSnapshot.IsLookupTarget(source.Text)) { targets.Add(source); continue; }
            var parts = Regex.Matches(source.Text, @"[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*")
                .Where(m => OcrSnapshot.IsLookupTarget(m.Value)).ToArray();
            if (parts.Length == 0 || source.Bounds.Width <= 0) continue;
            if (source.Alignment is { } alignment)
            {
                foreach (var part in parts)
                {
                    var corners = alignment.Where(c => c.SourceStart < part.Index + part.Length &&
                        c.SourceStart + c.Text.Length > part.Index).SelectMany(c => c.Corners).ToArray();
                    if (corners.Length == 0) continue;
                    var bounds = new Rect((int)Math.Floor(corners.Min(p => p.X)),
                        (int)Math.Floor(corners.Min(p => p.Y)), (int)Math.Ceiling(corners.Max(p => p.X)),
                        (int)Math.Ceiling(corners.Max(p => p.Y)));
                    targets.Add(part.Value == source.Text ? source : new(part.Value, bounds, source, part.Index));
                }
                continue;
            }
            using var write = DWrite.DWriteCreateFactory<IDWriteFactory>();
            using var format = write.CreateTextFormat("Segoe UI", 16);
            format.WordWrapping = WordWrapping.NoWrap;
            using var layout = write.CreateTextLayout(source.Text, format, float.MaxValue, float.MaxValue);
            double width = layout.Metrics.WidthIncludingTrailingWhitespace;
            if (width <= 0) continue;
            foreach (var part in parts)
            {
                var metrics = new HitTestMetrics[part.Length];
                layout.HitTestTextRange((uint)part.Index, (uint)part.Length, 0, 0, metrics, out uint count).CheckError();
                if (count == 0) continue;
                // Windows OCR gives one rectangle per token, with no character boxes or source font.
                // Estimate component positions using glyph advances, fitted to that original rectangle.
                double start = metrics.Take((int)count).Min(m => m.Left);
                double end = metrics.Take((int)count).Max(m => m.Left + m.Width);
                int left = Math.Clamp(source.Bounds.Left + (int)Math.Round(start / width * source.Bounds.Width), source.Bounds.Left, source.Bounds.Right - 1);
                int right = Math.Clamp(source.Bounds.Left + (int)Math.Round(end / width * source.Bounds.Width), left + 1, source.Bounds.Right);
                targets.Add(new(part.Value, new Rect(left, source.Bounds.Top, right, source.Bounds.Bottom), source, part.Index));
            }
        }
        return targets.ToArray();
    }
}
