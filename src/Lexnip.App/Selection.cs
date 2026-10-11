using System.Diagnostics;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
internal sealed partial class LookupController
{
    internal Task SelectAsync(Point point)
    {
        lock (sync)
        {
            if (state.Mode != LookupMode.Selection || state.Snapshot is null) return Task.CompletedTask;
            var snapshot = state.Snapshot;
            var target = snapshot.LookupTargets.FirstOrDefault(w => w.Bounds.Contains(point) &&
                IsLookupTarget(w.Text));
            if (target is null) return Task.CompletedTask;
            Cancel(); lifetime = new(); clock = Stopwatch.StartNew();
            Publish(new(++generation, LookupMode.Selection, IsLoading: true, Snapshot: snapshot, Context: snapshot.Context(target)));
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
        return ViewState.Snapshot?.LookupTargets.FirstOrDefault(w => w.Bounds.Contains(screen) && LookupController.IsLookupTarget(w.Text));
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
        if (ViewState.Context is not null && Panel.Contains(local)) return;
        handled = true;
        var target = ViewState.Snapshot?.LookupTargets.FirstOrDefault(w => w.Bounds.Contains(screen) && LookupController.IsLookupTarget(w.Text));
        if (target is not null) { Cursor = screen; LayoutPanel(); }
        _ = controller.SelectAsync(screen);
    }
    void PlaceSelectionPanel()
    {
        var target = ViewState.Snapshot!.LookupTargets.FirstOrDefault(w => w.Bounds.Contains(Cursor) && LookupController.IsLookupTarget(w.Text));
        if (target is null) return;
        int width = Panel.Width, height = Panel.Height, gap = Px(8);
        int left = Math.Clamp(target.Bounds.Left - Monitor.Left, 16, Monitor.Width - width - 16);
        int top = target.Bounds.Bottom - Monitor.Top + gap;
        // Keep the definition next to its word when the lower screen edge leaves no room.
        if (top + height > Monitor.Height - 16) top = target.Bounds.Top - Monitor.Top - height - gap;
        top = Math.Clamp(top, 16, Monitor.Height - height - 16);
        Panel = new(left, top, left + width, top + height);
    }
    partial void PaintSelection(nint dc)
    {
        if (ViewState.Mode != LookupMode.Selection || ViewState.Snapshot is null) return;
        if (!ReferenceEquals(selectionSnapshot, ViewState.Snapshot) || !selectionMonitor.Equals(Monitor) || selectionScale != Scale)
        {
            selectionSnapshot = ViewState.Snapshot; selectionMonitor = Monitor; selectionScale = Scale;
            selectionBackdrop = new(ViewState.Snapshot, Monitor, Scale);
        }
        selectionBackdrop!.Draw(dc);
        if (HoveredWord(hover) is { } hoveredWord)
        {
            var b = hoveredWord.Bounds;
            selectionBackdrop.Highlight(dc, new(b.Left - Monitor.Left, b.Top - Monitor.Top, b.Right - Monitor.Left, b.Bottom - Monitor.Top));
        }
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
