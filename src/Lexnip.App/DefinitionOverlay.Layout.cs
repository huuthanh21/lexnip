using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    internal enum DefinitionTab { Meaning, Usage, Context }
    internal sealed record TabItem(DefinitionTab Tab, string Text, Rect Bounds);
    internal sealed record LayoutSnapshot(Rect Panel = default, Rect Retry = default,
        HeaderLayout? Header = null, TabItem[]? Tabs = null, ScrollLayout? Content = null,
        Rect Footer = default, Rect Translation = default, Rect TranslationRetry = default);
    internal sealed record HeaderItem(string Text, int Kind, Rect Bounds);
    internal sealed record HeaderLayout(int Height, HeaderItem[] Items, Rect Title);
    internal sealed record PositionedRun(TextRun Run, Rect Bounds);
    internal sealed record ScrollLayout(Rect Viewport, PositionedRun[] Runs, int Offset, int Overflow,
        Rect Up, Rect Down, Rect WordTranslation, Rect TranslateAction);

    // Fixed panels let native fixtures exercise clipping without changing production placement.
    internal void LayoutPanel(Rect? fixedPanel = null)
    {
        if (fixedPanel is null && (ViewState.Context is null && ViewState.Error is null || !ViewState.IsOpen))
        {
            Layout = new();
            ContentOffset = 0;
            return;
        }
        palette ??= OverlayPalette.SystemTheme();
        var activeTab = EffectiveTab();
        if (ActiveTab != activeTab) ActiveTab = activeTab;
        Rect panel;
        if (fixedPanel is { } supplied) panel = supplied;
        else
        {
            int width = Math.Min(Px(492), Monitor.Width - 32);
            int baseHeight;
            if (IsDefinitionLoading) baseHeight = 188;
            else if (ViewState.Context is null) baseHeight = 144;
            else
            {
                int headerDip = (int)Math.Ceiling(MeasureHeader(new(0, 0, width, 0)).Height / Scale);
                int bodyDip = Math.Clamp(MeasureTabContentHeight(width) + 32, 112, 320);
                int footerDip = activeTab == DefinitionTab.Meaning ? 42 : 0;
                baseHeight = headerDip + 34 + bodyDip + footerDip;
            }
            if (HasRetryFooter) baseHeight += 52;
            int height = Math.Min(Px(baseHeight), Monitor.Height - 32);
            int left = Math.Clamp(Cursor.X - Monitor.Left + 24, 16, Monitor.Width - width - 16);
            int top = Math.Clamp(Cursor.Y - Monitor.Top + 24, 16, Monitor.Height - height - 16);
            panel = new(left, top, left + width, top + height);
            if (ViewState.Mode == LookupMode.Selection && ViewState.Snapshot is not null) panel = PlaceSelectionPanel(panel);
        }
        if (panel.Width <= 0)
        {
            Layout = new();
            ContentOffset = 0;
            return;
        }
        var retry = new Rect(panel.Left + Px(20), panel.Bottom - Px(46),
            Math.Min(panel.Left + Px(148), panel.Left + panel.Width / 2 - Px(8)), panel.Bottom - Px(12));
        var translationRetry = ViewState.Context is not null
            ? new Rect(Math.Max(panel.Left + panel.Width / 2 + Px(8), panel.Right - Px(180)), retry.Top, panel.Right - Px(20), retry.Bottom)
            : default;
        if (IsDefinitionLoading)
        {
            Layout = new(panel, retry);
            ContentOffset = 0;
            return;
        }
        var header = MeasureHeader(panel);
        var tabs = MeasureTabs(panel, panel.Top + header.Height);
        int contentTop = tabs.Length > 0 ? tabs[0].Bounds.Bottom : panel.Top + header.Height;
        int bottomLimit = HasRetryFooter ? retry.Top - Px(10) : panel.Bottom;
        var footer = default(Rect);
        var translation = default(Rect);
        if (ViewState.Context is not null && activeTab == DefinitionTab.Meaning)
        {
            int footerHeight = Px(42);
            footer = new(panel.Left, Math.Max(contentTop, bottomLimit - footerHeight), panel.Right, bottomLimit);
            string label = MeaningFooterLabel();
            int buttonWidth = Math.Min(Math.Max(1, footer.Width - Px(28)), textRenderer.Width(label, (float)(13 * Scale), 600) + Px(38));
            int buttonTop = footer.Top + (footer.Height - Px(28)) / 2;
            translation = new(footer.Left + Px(14), buttonTop, footer.Left + Px(14) + buttonWidth, buttonTop + Px(28));
            bottomLimit = footer.Top;
        }
        var contentArea = new Rect(panel.Left, contentTop, panel.Right, Math.Max(contentTop, bottomLimit));
        var content = LayoutScroll(contentArea, ActiveTabRuns(), ContentOffset);
        if (activeTab == DefinitionTab.Context) translation = content.TranslateAction;
        ContentOffset = content.Offset;
        Layout = new(panel, retry, header, tabs, content, footer, translation, translationRetry);
    }

    int BulletIndent(TextRun run) => run.Bullet ? Px(14) : 0;

    ScrollLayout LayoutScroll(Rect area, List<TextRun> runs, int offset)
    {
        int padX = Px(20), padY = Px(16), controls = Px(36);
        int fullWidth = Math.Max(1, area.Width - padX * 2);
        var viewportHeight = Math.Max(0, area.Height - padY * 2);
        var heights = MeasureRuns(runs, fullWidth);
        int total = TotalHeight(runs, heights);
        int overflow = Math.Max(0, total - viewportHeight);
        int rightEdge = area.Right - padX;
        if (overflow > 0)
        {
            rightEdge = Math.Max(area.Left + padX + 1, area.Right - controls - Px(8));
            heights = MeasureRuns(runs, Math.Max(1, rightEdge - (area.Left + padX)));
            total = TotalHeight(runs, heights);
            overflow = Math.Max(0, total - viewportHeight);
        }
        var viewport = new Rect(area.Left + padX, area.Top + padY, rightEdge, area.Bottom - padY);
        offset = Math.Clamp(offset, 0, overflow);
        var up = new Rect(area.Right - controls, area.Top + padY, area.Right - Px(8), area.Top + padY + Px(28));
        var down = new Rect(up.Left, area.Bottom - padY - Px(28), up.Right, area.Bottom - padY);
        var wordTranslation = default(Rect);
        var translateAction = default(Rect);
        var positioned = new List<PositionedRun>();
        int y = viewport.Top - offset;
        for (int i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            int indent = BulletIndent(run);
            var bounds = new Rect(viewport.Left + indent, y, viewport.Right, y + heights[i]);
            if (run.Kind == RunKind.TranslateAction)
            {
                int buttonWidth = Math.Min(viewport.Width, textRenderer.Width(run.Value, (float)(13 * Scale), 600) + Px(42));
                bounds = new(viewport.Left, y, viewport.Left + buttonWidth, y + heights[i]);
                var visible = new Rect(bounds.Left, Math.Max(bounds.Top, viewport.Top), bounds.Right, Math.Min(bounds.Bottom, viewport.Bottom));
                if (visible.Height > 0) translateAction = visible;
            }
            else if (run.Kind == RunKind.TranslationPeek)
            {
                var visible = new Rect(bounds.Left, Math.Max(bounds.Top, viewport.Top), bounds.Right, Math.Min(bounds.Bottom, viewport.Bottom));
                if (visible.Height > 0) wordTranslation = visible;
            }
            positioned.Add(new(run, bounds));
            y += heights[i] + (int)(run.Gap * Scale);
        }
        return new(viewport, positioned.ToArray(), offset, overflow, up, down, wordTranslation, translateAction);
    }

    int TotalHeight(List<TextRun> runs, List<int> heights)
        => heights.Sum() + runs.Take(Math.Max(0, runs.Count - 1)).Sum(run => (int)(run.Gap * Scale));
}
