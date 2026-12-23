using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    HeaderLayout MeasureHeader(Rect panel)
    {
        int x = panel.Left + Px(20), right = panel.Right - Px(20), start = x;
        int titleHeight = Math.Max(Px(30), textRenderer.Measure(DefinitionTitle(ViewState), (float)(23 * Scale), 600, Math.Max(1, right - x)));
        var title = new Rect(x, panel.Top + Px(14), right, panel.Top + Px(14) + titleHeight);
        int y = title.Bottom + Px(4);
        if (ViewState.Definition is not { } definition) return new(y - panel.Top + Px(4), [], title);
        var items = new List<(string Text, int Kind)>();
        if (definition.CefrLevel is { } level) items.Add((level, 2));
        if (definition.Ipa is { } ipa) items.Add(("/" + ipa.Trim('/') + "/", 0));
        items.Add((definition.PartOfSpeech, 3));
        items.AddRange(definition.UsageLabels.Select(label => (label, 1)));
        var positioned = new List<HeaderItem>();
        int rowHeight = Px(20);
        foreach (var (label, kind) in items)
        {
            int weight = kind == 2 ? 600 : 400;
            double size = kind switch { 2 => 11, 1 => 11.5, _ => 13.5 };
            bool italic = kind == 3;
            int pad = kind is 1 or 2 ? Px(14) : 0;
            int width = Math.Min(right - start, textRenderer.Width(label, (float)(size * Scale), weight, italic) + pad);
            if (x > start && x + width > right) { x = start; y += rowHeight + Px(4); rowHeight = Px(20); }
            int height = kind == 0 ? Math.Max(Px(20), textRenderer.Measure(label, (float)(size * Scale), weight, width)) : Px(20);
            rowHeight = Math.Max(rowHeight, height);
            var bounds = new Rect(x, y, x + width, y + height);
            positioned.Add(new(label, kind, bounds));
            x += width + Px(8);
        }
        return new(y - panel.Top + rowHeight + Px(8), positioned.ToArray(), title);
    }

    void PaintHeader(nint dc, HeaderLayout header)
    {
        foreach (var item in header.Items)
        {
            if (item.Kind == 2)
            {
                textRenderer.Rounded(dc, item.Bounds, palette.CefrColor(item.Text), null, (float)(4 * Scale));
                Text(dc, item.Bounds, item.Text, 11, 600, palette.OnCefr, 0x1 | 0x4 | 0x20);
            }
            else if (item.Kind == 1)
            {
                textRenderer.Rounded(dc, item.Bounds, palette.ChipFill,
                    palette.HighContrastMode ? palette.Stroke : null, (float)(10 * Scale));
                Text(dc, item.Bounds, item.Text, 11.5, 400, palette.Secondary, 0x1 | 0x4 | 0x20);
            }
            else if (item.Kind == 3)
                textRenderer.Draw(dc, item.Bounds, item.Text, (float)(13.5 * Scale), 400, palette.Secondary, 0x4 | 0x20, italic: true);
            else
                Text(dc, item.Bounds, item.Text, 13.5, 400, palette.Secondary, item.Bounds.Height > Px(20) ? 0x10u : 0x24u);
        }
    }

    TabItem[] MeasureTabs(Rect panel, int top)
    {
        if (ViewState.Context is null) return [];
        var tabs = new List<(DefinitionTab Tab, string Label)> { (DefinitionTab.Meaning, "Meaning") };
        if (HasUsageContent) tabs.Add((DefinitionTab.Usage, "Usage & examples"));
        tabs.Add((DefinitionTab.Context, ViewState.Translation is not null ? "Context · VI" : "Context"));
        int x = panel.Left + Px(16), right = panel.Right - Px(16), height = Px(34);
        var positioned = new List<TabItem>();
        foreach (var (tab, label) in tabs)
        {
            int width = Math.Min(Math.Max(1, right - x), textRenderer.Width(label, (float)(13 * Scale), 600) + Px(12));
            positioned.Add(new(tab, label, new(x, top, x + width, top + height)));
            x += width + Px(10);
        }
        return positioned.ToArray();
    }

    void PaintTabs(nint dc, TabItem[] tabs)
    {
        if (tabs.Length == 0) return;
        int bottom = tabs[0].Bounds.Bottom;
        Fill(dc, new(Panel.Left + 1, bottom - 1, Panel.Right - 1, bottom), palette.Divider);
        var activeTab = EffectiveTab();
        foreach (var item in tabs)
        {
            bool active = item.Tab == activeTab;
            bool hovered = item.Bounds.Contains(hover);
            Text(dc, new(item.Bounds.Left, item.Bounds.Top, item.Bounds.Right, bottom - Px(2)), item.Text,
                13, active ? 600 : 400, active || hovered ? palette.Text : palette.Secondary, 0x1 | 0x4 | 0x20);
            if (active)
            {
                var indicator = new Rect(item.Bounds.Left + Px(4), bottom - Px(2), item.Bounds.Right - Px(4), bottom);
                textRenderer.Rounded(dc, indicator, palette.Accent, null, (float)(1 * Scale));
            }
        }
    }
}
