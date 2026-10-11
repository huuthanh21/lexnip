using System.Diagnostics;
using Lexnip.OverlayPrototype;
using static Lexnip.OverlayPrototype.Native;
namespace Lexnip.App;
internal sealed partial class LookupController
{
    internal Task SelectAsync(Point point)
    {
        lock (sync)
        {
            if (state.Mode != LookupMode.Selection || state.Snapshot is null) return Task.CompletedTask;
            var snapshot = state.Snapshot;
            var target = snapshot.Words.FirstOrDefault(w => w.Bounds.Contains(point) &&
                System.Text.RegularExpressions.Regex.IsMatch(OcrSnapshot.CleanWord(w.Text), @"^[A-Za-z]+(?:['’-][A-Za-z]+)*$"));
            if (target is null) return Task.CompletedTask;
            Cancel(); lifetime = new(); clock = Stopwatch.StartNew();
            Publish(new(++generation, LookupMode.Selection, IsLoading: true, Snapshot: snapshot, Context: snapshot.Context(target)));
            return DefineAsync(generation, lifetime.Token);
        }
    }
}
internal sealed partial class DefinitionOverlay
{
    partial void SelectionClick(Point screen, ref bool handled)
    {
        if (ViewState.Mode != LookupMode.Selection) return;
        var local = new Point(screen.X - Monitor.Left, screen.Y - Monitor.Top);
        // Panel actions continue through the shared handler. All other clicks retain selection.
        if (ViewState.Context is not null && Panel.Contains(local)) return;
        handled = true;
        var target = ViewState.Snapshot?.Words.FirstOrDefault(w => w.Bounds.Contains(screen));
        if (target is not null) { Cursor = screen; LayoutPanel(); }
        _ = controller.SelectAsync(screen);
    }
    void PlaceSelectionPanel()
    {
        var width = Panel.Width; var height = Panel.Height;
        var candidates = new[] { Panel, new Rect(16,16,16+width,16+height), new Rect(Monitor.Width-width-16,16,Monitor.Width-16,16+height), new Rect(16,Monitor.Height-height-16,16+width,Monitor.Height-16), new Rect(Monitor.Width-width-16,Monitor.Height-height-16,Monitor.Width-16,Monitor.Height-16) };
        int Covered(Rect panel) => ViewState.Snapshot!.Words.Count(w => w.Bounds.Left - Monitor.Left < panel.Right && w.Bounds.Right - Monitor.Left > panel.Left && w.Bounds.Top - Monitor.Top < panel.Bottom && w.Bounds.Bottom - Monitor.Top > panel.Top);
        Panel = candidates.OrderBy(Covered).First();
        RetryBounds = new(Panel.Left+16,Panel.Bottom-(int)(58*Scale),Panel.Left+(int)(140*Scale),Panel.Bottom-16);
    }
    partial void PaintSelection(nint dc)
    {
        if (ViewState.Mode != LookupMode.Selection || ViewState.Snapshot is null) return;
        PlaceSelectionPanel();
        foreach (var word in ViewState.Snapshot.Words)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(OcrSnapshot.CleanWord(word.Text), @"^[A-Za-z]+(?:['’-][A-Za-z]+)*$")) continue;
            var bounds = word.Bounds;
            var underline = new Rect(bounds.Left - Monitor.Left, bounds.Bottom - Monitor.Top,
                bounds.Right - Monitor.Left, bounds.Bottom - Monitor.Top + Math.Max(2, (int)(2 * Scale)));
            Fill(dc, underline, 0x006AD6FF);
        }
    }
}
