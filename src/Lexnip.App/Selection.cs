using System.Diagnostics;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
internal sealed partial class LookupController
{
    internal bool CloseSelectionDefinition()
    {
        lock (sync)
        {
            if (state is not { Mode: LookupMode.Selection, Context: not null, Snapshot: { } snapshot }) return false;
            Cancel();
            Publish(new(++generation, LookupMode.Selection, Snapshot: snapshot) { SourceApplication = state.SourceApplication, TranslationLanguage = state.TranslationLanguage });
            return true;
        }
    }

    internal Task SelectAsync(Point point, int padding = 3)
    {
        lock (sync)
        {
            if (state.Mode != LookupMode.Selection || state.Snapshot is null) return Task.CompletedTask;
            var snapshot = state.Snapshot;
            var target = snapshot.SelectionTarget(point, padding);
            if (target is null) return Task.CompletedTask;
            Cancel(); lifetime = new(); clock = Stopwatch.StartNew();
            Publish(new(++generation, LookupMode.Selection, IsLoading: true, Snapshot: snapshot, Context: snapshot.Context(target), SelectedTarget: target)
                { SourceApplication = state.SourceApplication, TranslationLanguage = state.TranslationLanguage });
            return DefineAsync(generation, lifetime.Token);
        }
    }
}
internal sealed partial class DefinitionOverlay
{
    OcrSnapshot? selectionSnapshot;
    SelectionBackdrop? selectionBackdrop;
    Rect selectionMonitor;
    double selectionScale;
    CapturedWord? HoveredWord(Point local)
    {
        if (ViewState.Mode != LookupMode.Selection || Panel.Contains(local)) return null;
        var screen = new Point(local.X + Monitor.Left, local.Y + Monitor.Top);
        return ViewState.Snapshot?.SelectionTarget(screen, Px(3));
    }
    void ResetSelectionBackdrop()
    {
        selectionSnapshot = null; selectionBackdrop = null;
    }
    partial void SelectionClick(Point screen, ref bool handled)
    {
        if (ViewState.Mode != LookupMode.Selection) return;
        var local = new Point(screen.X - Monitor.Left, screen.Y - Monitor.Top);
        // Panel actions continue through the shared handler. All other clicks retain selection.
        if ((ViewState.Context is not null || ViewState.Error is not null) && Panel.Contains(local)) return;
        handled = true;
        var target = ViewState.Snapshot?.SelectionTarget(screen, Px(3));
        if (target is not null) { Cursor = screen; LayoutPanel(); }
        _ = controller.SelectAsync(screen, Px(3));
    }
    Rect PlaceSelectionPanel(Rect panel)
    {
        var target = ViewState.Snapshot!.SelectionTarget(Cursor, Px(3));
        if (target is null) return panel;
        int width = panel.Width, height = panel.Height, gap = Px(8);
        int left = Math.Clamp(target.Bounds.Left - Monitor.Left, 16, Monitor.Width - width - 16);
        int top = target.Bounds.Bottom - Monitor.Top + gap;
        // Keep the definition next to its word when the lower screen edge leaves no room.
        if (top + height > Monitor.Height - 16) top = target.Bounds.Top - Monitor.Top - height - gap;
        top = Math.Clamp(top, 16, Monitor.Height - height - 16);
        return new(left, top, left + width, top + height);
    }
    Rect LocalWordBounds(CapturedWord word) => new(word.Bounds.Left - Monitor.Left, word.Bounds.Top - Monitor.Top,
        word.Bounds.Right - Monitor.Left, word.Bounds.Bottom - Monitor.Top);
    partial void PaintLookupBackdrop(nint dc)
    {
        if (ViewState.Snapshot is null) return;
        if (ViewState.Mode == LookupMode.Direct)
        {
            if (ViewState.SelectedTarget is not { } target) return;
            var bounds = LocalWordBounds(target);
            if (ViewState.Snapshot.Desktop is { } desktop) SelectionBackdrop.Highlight(dc, desktop, bounds);
            else
            {
                // Synthetic previews/checks have no captured glyphs to tint.
                Rounded(dc, bounds, 0x00C0F2FC, 0x00C0F2FC, 3);
                textRenderer.Draw(dc, bounds, target.Text, Math.Max(1, bounds.Height * .8f), 400, palette.Text, 0x20);
            }
            return;
        }
        if (ViewState.Mode != LookupMode.Selection) return;
        if (!ReferenceEquals(selectionSnapshot, ViewState.Snapshot) || !selectionMonitor.Equals(Monitor) || selectionScale != Scale)
        {
            selectionSnapshot = ViewState.Snapshot; selectionMonitor = Monitor; selectionScale = Scale;
            selectionBackdrop = new(ViewState.Snapshot, Monitor, Scale);
        }
        selectionBackdrop!.Draw(dc);
        if (ViewState.SelectedTarget is { } selected) selectionBackdrop.Highlight(dc, LocalWordBounds(selected));
        if (HoveredWord(hover) is { } hoveredWord && !ReferenceEquals(hoveredWord, ViewState.SelectedTarget))
            selectionBackdrop.Highlight(dc, LocalWordBounds(hoveredWord));
        // Synthetic previews/checks have no screenshot; draw their OCR words in place.
        if (ViewState.Snapshot.Desktop is null)
            foreach (var word in ViewState.Snapshot.Words)
            {
                var b = word.Bounds;
                textRenderer.Draw(dc, new(b.Left - Monitor.Left, b.Top - Monitor.Top, b.Right - Monitor.Left, b.Bottom - Monitor.Top),
                    word.Text, Math.Max(1, b.Height * .8f), 400, palette.Text, 0x20);
            }
    }
}
