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
    readonly ID2D1StrokeStyle dashedStroke;

    internal OverlayTextRenderer()
    {
        target = drawing.CreateDCRenderTarget(new RenderTargetProperties(RenderTargetType.Software,
            new Vortice.DCommon.PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Ignore), 96, 96, RenderTargetUsage.None, FeatureLevel.Default));
        target.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Cleartype;
        dashedStroke = drawing.CreateStrokeStyle(new StrokeStyleProperties { DashStyle = DashStyle.Dash });
    }
    IDWriteTextFormat Format(float size, int weight, uint flags, bool symbol, bool italic = false)
    {
        var format = write.CreateTextFormat(symbol ? "Segoe Fluent Icons" : "Segoe UI", null, (FontWeight)weight,
            italic ? FontStyle.Italic : FontStyle.Normal, FontStretch.Normal, size, "en-US");
        format.WordWrapping = (flags & 0x20) != 0 ? WordWrapping.NoWrap : WordWrapping.Wrap;
        format.TextAlignment = (flags & 0x1) != 0 ? TextAlignment.Center : TextAlignment.Leading;
        format.ParagraphAlignment = (flags & 0x4) != 0 ? ParagraphAlignment.Center : ParagraphAlignment.Near;
        return format;
    }
    static void ApplyBold(IDWriteTextLayout layout, TextRange[]? ranges)
    {
        if (ranges is null) return;
        foreach (var range in ranges) layout.SetFontWeight(FontWeight.Bold, range);
    }
    internal int Measure(string text, float size, int weight, int width, bool italic = false, TextRange[]? boldRanges = null)
    {
        using var format = Format(size, weight, 0, false, italic);
        using var layout = write.CreateTextLayout(text, format, Math.Max(1, width), float.MaxValue);
        ApplyBold(layout, boldRanges);
        return (int)Math.Ceiling(layout.Metrics.Height);
    }
    internal int Width(string text, float size, int weight, bool italic = false)
    {
        using var format = Format(size, weight, 0x20, false, italic);
        using var layout = write.CreateTextLayout(text, format, float.MaxValue, float.MaxValue);
        return (int)Math.Ceiling(layout.Metrics.WidthIncludingTrailingWhitespace);
    }
    internal void Rounded(nint dc, Rect area, uint fill, uint? stroke, float radius, uint? bodyFill = null, float bodyTop = 0, bool dashed = false)
    {
        if (area.Width <= 0 || area.Height <= 0) return;
        target.BindDC(dc, new Vortice.RawRect(area.Left, area.Top, area.Right, area.Bottom));
        target.AntialiasMode = AntialiasMode.PerPrimitive;
        static Color4 Color(uint value) => new((value & 255) / 255f, ((value >> 8) & 255) / 255f, ((value >> 16) & 255) / 255f, 1);
        using var brush = target.CreateSolidColorBrush(Color(fill));
        float inset = stroke is null ? 0 : .5f;
        var shape = new RoundedRectangle(new Vortice.RawRectF(inset, inset, area.Width - inset, area.Height - inset), radius, radius);
        target.BeginDraw();
        target.FillRoundedRectangle(shape, brush);
        if (bodyFill is { } body && bodyTop < area.Height)
        {
            // Clip a second fill of the same geometry, preserving the bottom corners.
            using var bodyBrush = target.CreateSolidColorBrush(Color(body));
            target.PushAxisAlignedClip(new Vortice.RawRectF(0, Math.Max(0, bodyTop), area.Width, area.Height), AntialiasMode.Aliased);
            target.FillRoundedRectangle(shape, bodyBrush);
            target.PopAxisAlignedClip();
        }
        if (stroke is { } border)
        {
            using var pen = target.CreateSolidColorBrush(Color(border));
            if (dashed) target.DrawRoundedRectangle(shape, pen, 1, dashedStroke);
            else target.DrawRoundedRectangle(shape, pen, 1);
        }
        target.EndDraw().CheckError();
    }
    internal void Draw(nint dc, Rect area, string text, float size, int weight, uint color, uint flags, bool symbol = false,
        int highlightStart = -1, string? highlightWord = null, bool italic = false, int italicStart = -1, TextRange[]? boldRanges = null)
    {
        if (area.Width <= 0 || area.Height <= 0) return;
        using var format = Format(size, weight, flags, symbol, italic);
        using var layout = write.CreateTextLayout(text, format, area.Width, area.Height);
        ApplyBold(layout, boldRanges);
        if (italicStart >= 0 && italicStart < text.Length)
            layout.SetFontStyle(FontStyle.Italic, new TextRange((uint)italicStart, (uint)(text.Length - italicStart)));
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
    public void Dispose() { dashedStroke.Dispose(); target.Dispose(); drawing.Dispose(); write.Dispose(); }
}
