using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    HeaderLayout MeasureHeader(Rect panel)
    {
        int x = panel.Left + Px(18), y = panel.Top + Px(48);
        int right = panel.Right - Px(18), start = x;
        if (ViewState.Definition is not { } definition) return new(Px(52), []);
        var items = new List<(string Text, int Kind)>();
        if (definition.CefrLevel is { } level) items.Add((level, 2));
        if (definition.Ipa is { } ipa) items.Add(("/" + ipa.Trim('/') + "/", 0));
        items.Add((definition.PartOfSpeech, 1));
        items.AddRange(definition.UsageLabels.Select(label => (label, 1)));
        var positioned = new List<HeaderItem>();
        foreach (var (label, kind) in items)
        {
            int weight = kind == 2 ? 600 : 400;
            double size = kind == 0 ? 14 : 11;
            int width = Math.Min(right - start, textRenderer.Width(label, (float)(size * Scale), weight) + Px(kind == 0 ? 0 : 12));
            if (x > start && x + width > right) { x = start; y += Px(26); }
            var bounds = new Rect(x, y, x + width, y + Px(20));
            positioned.Add(new(label, kind, bounds));
            x += width + Px(8);
        }
        return new(y - panel.Top + Px(28), positioned.ToArray());
    }

    void PaintHeader(nint dc, HeaderLayout header)
    {
        foreach (var item in header.Items)
        {
            if (item.Kind != 0)
                textRenderer.Rounded(dc, item.Bounds, item.Kind == 2 ? palette.CefrColor(item.Text) : palette.Card,
                    item.Kind == 2 ? null : palette.Stroke, (float)(4 * Scale));
            Text(dc, item.Bounds, item.Text, item.Kind == 0 ? 14 : 11, item.Kind == 2 ? 600 : 400,
                item.Kind == 2 ? palette.OnCefr : palette.Secondary, 0x4 | 0x20 | (item.Kind == 0 ? 0u : 1u));
        }
    }
}
