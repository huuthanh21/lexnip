using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    internal sealed record LayoutSnapshot(Rect Panel = default, Rect Retry = default,
        HeaderLayout? Header = null, ScrollLayout? Content = null, Rect Translation = default,
        Rect TranslationRetry = default, ScrollLayout? Translated = null);
    internal sealed record HeaderItem(string Text, int Kind, Rect Bounds);
    internal sealed record HeaderLayout(int Height, HeaderItem[] Items);
    internal sealed record PositionedRun(TextRun Run, Rect Bounds, Rect Card = default);
    internal sealed record ScrollLayout(Rect Viewport, PositionedRun[] Runs, int Offset, int Overflow,
        Rect Up, Rect Down, Rect Context, Rect VietnameseMeaning, Rect Usage);

    // Fixed panels let native fixtures exercise clipping without changing production placement.
    internal void LayoutPanel(Rect? fixedPanel = null)
    {
        if (fixedPanel is null && (ViewState.Context is null && ViewState.Error is null || !ViewState.IsOpen))
        {
            Layout = new();
            ContentOffset = TranslationOffset = 0;
            return;
        }
        Rect panel;
        if (fixedPanel is { } supplied) panel = supplied;
        else
        {
            int width = Math.Min(Px(520), Monitor.Width - 32);
            int baseHeight = IsDefinitionLoading ? 196 : ViewState.Context is null ? 144 :
                (int)Math.Ceiling(MeasureHeader(new(0, 0, width, 0)).Height / Scale) + 40 + Math.Min(UsageExpanded ? 304 : 260, MeasureDefinitionHeight(width));
            if (HasRetryFooter) baseHeight += 56;
            int height = Math.Min(Px(baseHeight + (IsDefinitionLoading ? 0 : TranslationExtraHeight(width))), Monitor.Height - 32);
            int left = Math.Clamp(Cursor.X - Monitor.Left + 24, 16, Monitor.Width - width - 16);
            int top = Math.Clamp(Cursor.Y - Monitor.Top + 24, 16, Monitor.Height - height - 16);
            panel = new(left, top, left + width, top + height);
            if (ViewState.Mode == LookupMode.Selection && ViewState.Snapshot is not null) panel = PlaceSelectionPanel(panel);
        }
        if (panel.Width <= 0)
        {
            Layout = new();
            ContentOffset = TranslationOffset = 0;
            return;
        }
        var retry = new Rect(panel.Left + Px(20), panel.Bottom - Px(52), Math.Min(panel.Left + Px(148), panel.Left + panel.Width / 2 - Px(8)), panel.Bottom - Px(16));
        if (IsDefinitionLoading)
        {
            Layout = new(panel, retry);
            ContentOffset = TranslationOffset = 0;
            return;
        }
        var header = MeasureHeader(panel);
        var translation = default(Rect);
        var translationRetry = default(Rect);
        bool expandedTranslation = ViewState.IsTranslationLoading || ViewState.Translation is not null || ViewState.TranslationError is not null;
        if (ViewState.Context is not null)
        {
            int bottom = HasRetryFooter ? retry.Top - Px(20) : panel.Bottom - Px(16);
            int available = Math.Max(0, bottom - panel.Top);
            int height = Math.Min(Px(expandedTranslation ? TranslationPreferredHeight(panel.Width) : 36), available / 2);
            translation = new(panel.Left + Px(24), bottom - height, panel.Right - Px(24), bottom);
            if (!expandedTranslation)
                translation.Right = Math.Min(translation.Right, translation.Left + textRenderer.Width(TranslateContextLabel, (float)(14 * Scale), 400) + Px(40));
            translationRetry = new(Math.Max(panel.Left + panel.Width / 2 + Px(8), panel.Right - Px(180)), retry.Top, panel.Right - Px(20), retry.Bottom);
        }
        int contentBottom = ViewState.Context is not null ? translation.Top + (expandedTranslation ? Px(12) : 0) :
            HasRetryFooter ? retry.Top - Px(12) : panel.Bottom - Px(16);
        var content = LayoutScroll(new(panel.Left + Px(6), panel.Top + header.Height, panel.Right - Px(6), contentBottom), DefinitionRuns(), ContentOffset);
        var translated = ViewState.Context is not null && expandedTranslation ? LayoutScroll(translation, TranslationRuns(), TranslationOffset) : null;
        ContentOffset = content.Offset;
        TranslationOffset = translated?.Offset ?? 0;
        Layout = new(panel, retry, header, content, translation, translationRetry, translated);
    }

    int BulletIndent(TextRun run) => run.Bullet ? Px(16) : 0;

    static bool IsBodyOf(TextRun run, DefinitionSection section) => run.SectionBody && run.Section == section;

    (int Top, int Bottom) SectionBodyPadding(List<TextRun> runs, int index)
    {
        var run = runs[index];
        if (!run.SectionBody) return (0, 0);
        return (index > 0 && IsBodyOf(runs[index - 1], run.Section) ? 0 : Px(16),
            index + 1 < runs.Count && IsBodyOf(runs[index + 1], run.Section) ? 0 : Px(16));
    }

    ScrollLayout LayoutScroll(Rect area, List<TextRun> runs, int offset)
    {
        int controls = Px(40), pad = Px(12);
        var viewport = new Rect(area.Left + pad, area.Top + pad, area.Right - controls - pad, area.Bottom - pad);
        var heights = MeasureRuns(runs, Math.Max(1, viewport.Width));
        int total = heights.Sum() + runs.Take(Math.Max(0, runs.Count - 1)).Sum(run => (int)(run.Gap * Scale));
        int overflow = Math.Max(0, total - Math.Max(0, viewport.Height));
        offset = Math.Clamp(offset, 0, overflow);
        var up = new Rect(area.Right - controls, area.Top + pad, area.Right - Px(4), area.Top + pad + Px(32));
        var down = new Rect(up.Left, area.Bottom - pad - Px(32), up.Right, area.Bottom - pad);
        var context = default(Rect);
        var vietnameseMeaning = default(Rect);
        var usage = default(Rect);
        var positioned = new List<PositionedRun>();
        int y = viewport.Top - offset;
        for (int i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            var bounds = new Rect(viewport.Left, y, viewport.Right, y + heights[i]);
            var card = default(Rect);
            if (run.IsExpander)
            {
                bounds.Right = overflow > 0 ? viewport.Right : area.Right - pad;
                int cardBottom = bounds.Bottom;
                for (int body = i + 1; body < runs.Count && IsBodyOf(runs[body], run.Section); body++)
                    cardBottom += (int)(runs[body - 1].Gap * Scale) + heights[body];
                card = new(bounds.Left, bounds.Top, bounds.Right, cardBottom);
                var visible = new Rect(bounds.Left, Math.Max(bounds.Top, viewport.Top), bounds.Right, Math.Min(bounds.Bottom, viewport.Bottom));
                if (visible.Height > 0)
                {
                    if (run.Section == DefinitionSection.Context) context = visible;
                    else if (run.Section == DefinitionSection.VietnameseMeaning) vietnameseMeaning = visible;
                    else if (run.Section == DefinitionSection.Usage) usage = visible;
                }
            }
            else if (run.SectionBody)
            {
                var (top, bottom) = SectionBodyPadding(runs, i);
                bounds = new(viewport.Left + Px(16) + BulletIndent(run), y + top, viewport.Right - Px(16), y + heights[i] - bottom);
            }
            positioned.Add(new(run, bounds, card));
            y += heights[i] + (int)(run.Gap * Scale);
        }
        return new(viewport, positioned.ToArray(), offset, overflow, up, down, context, vietnameseMeaning, usage);
    }
}
