using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Rect = Lexnip.App.Platform.Native.Rect;

namespace Lexnip.App;

// DirectWrite uses natural glyph advances and ClearType rather than GDI's integer text metrics.
// Both measurement and painting use the same layout, in physical pixels at the overlay's DPI.
internal sealed class OverlayTextRenderer : IDisposable
{
    readonly IDWriteFactory write = DWrite.DWriteCreateFactory<IDWriteFactory>();
    readonly ID2D1Factory drawing = D2D1.D2D1CreateFactory<ID2D1Factory>();
    readonly ID2D1DCRenderTarget target;

    internal OverlayTextRenderer()
    {
        target = drawing.CreateDCRenderTarget(new RenderTargetProperties(RenderTargetType.Software,
            new Vortice.DCommon.PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Ignore), 96, 96, RenderTargetUsage.None, FeatureLevel.Default));
        target.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Cleartype;
    }
    IDWriteTextFormat Format(float size, int weight, uint flags, bool symbol)
    {
        var format = write.CreateTextFormat(symbol ? "Segoe Fluent Icons" : "Segoe UI", null, (FontWeight)weight,
            FontStyle.Normal, FontStretch.Normal, size, "en-US");
        format.WordWrapping = (flags & 0x20) != 0 ? WordWrapping.NoWrap : WordWrapping.Wrap;
        format.TextAlignment = (flags & 0x1) != 0 ? TextAlignment.Center : TextAlignment.Leading;
        format.ParagraphAlignment = (flags & 0x4) != 0 ? ParagraphAlignment.Center : ParagraphAlignment.Near;
        return format;
    }
    internal int Measure(string text, float size, int weight, int width)
    {
        using var format = Format(size, weight, 0, false);
        using var layout = write.CreateTextLayout(text, format, Math.Max(1, width), float.MaxValue);
        return (int)Math.Ceiling(layout.Metrics.Height);
    }
    internal void Draw(nint dc, Rect area, string text, float size, int weight, uint color, uint flags, bool symbol = false,
        int highlightStart = -1, string? highlightWord = null)
    {
        if (area.Width <= 0 || area.Height <= 0) return;
        using var format = Format(size, weight, flags, symbol);
        using var layout = write.CreateTextLayout(text, format, area.Width, area.Height);
        target.BindDC(dc, new Vortice.RawRect(area.Left, area.Top, area.Right, area.Bottom));
        using var brush = target.CreateSolidColorBrush(new Color4((color & 255) / 255f, ((color >> 8) & 255) / 255f, ((color >> 16) & 255) / 255f, 1));
        target.BeginDraw();
        if (!string.IsNullOrEmpty(highlightWord))
        {
            // Captured contexts identify the actual occurrence, including repeated words.
            // Synthetic previews can locate a whole word when no captured offset exists.
            if (highlightStart < 0 || highlightStart + highlightWord.Length > text.Length ||
                !text.AsSpan(highlightStart, highlightWord.Length).Equals(highlightWord, StringComparison.OrdinalIgnoreCase))
            {
                var match = System.Text.RegularExpressions.Regex.Match(text,
                    @"(?<![\p{L}\p{N}'’-])" + System.Text.RegularExpressions.Regex.Escape(highlightWord) + @"(?![\p{L}\p{N}'’-])",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                highlightStart = match.Success ? match.Index : -1;
            }
            if (highlightStart >= 0)
            {
                var metrics = new HitTestMetrics[highlightWord.Length];
                layout.HitTestTextRange((uint)highlightStart, (uint)highlightWord.Length, 0, 0, metrics, out uint count).CheckError();
                using var highlight = target.CreateSolidColorBrush(new Color4(245 / 255f, 210 / 255f, 32 / 255f, .28f));
                target.PushAxisAlignedClip(new Vortice.RawRectF(0, 0, area.Width, area.Height), AntialiasMode.Aliased);
                for (int i = 0; i < count; i++)
                {
                    var box = metrics[i];
                    target.FillRectangle(new Vortice.RawRectF(box.Left - 1, box.Top, box.Left + box.Width + 1, box.Top + box.Height), highlight);
                }
                target.PopAxisAlignedClip();
            }
        }
        target.DrawTextLayout(Vector2.Zero, layout, brush, DrawTextOptions.Clip);
        target.EndDraw().CheckError();
    }
    public void Dispose() { target.Dispose(); drawing.Dispose(); write.Dispose(); }
}
