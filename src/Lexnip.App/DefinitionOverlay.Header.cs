using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    // Measurement and painting share the same wrapping so optional metadata never clips.
    int DefinitionHeader(nint dc = 0)
    {
        int x = Panel.Left + Px(18), y = Panel.Top + Px(48);
        int right = Panel.Right - Px(18), start = x;
        if (ViewState.Definition is not { } definition) return Px(52);
        var items = new List<(string Text, int Kind)>();
        if (definition.CefrLevel is { } level) items.Add((level, 2));
        if (definition.Ipa is { } ipa) items.Add(("/" + ipa.Trim('/') + "/", 0));
        items.Add((definition.PartOfSpeech, 1));
        items.AddRange(definition.UsageLabels.Select(label => (label, 1)));
        foreach (var (label, kind) in items)
        {
            int weight = kind == 2 ? 600 : 400;
            double size = kind == 0 ? 14 : 11;
            int width = Math.Min(right - start, textRenderer.Width(label, (float)(size * Scale), weight) + Px(kind == 0 ? 0 : 12));
            if (x > start && x + width > right) { x = start; y += Px(26); }
            var bounds = new Rect(x, y, x + width, y + Px(20));
            if (dc != 0)
            {
                if (kind != 0)
                    textRenderer.Rounded(dc, bounds, kind == 2 ? palette.CefrColor(label) : palette.Card,
                        kind == 2 ? null : palette.Stroke, (float)(4 * Scale));
                Text(dc, bounds, label, size, weight, kind == 2 ? palette.OnCefr : palette.Secondary,
                    0x4 | 0x20 | (kind == 0 ? 0u : 1u));
            }
            x += width + Px(8);
        }
        return y - Panel.Top + Px(28);
    }
}
