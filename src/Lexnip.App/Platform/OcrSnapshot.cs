using System.Text.RegularExpressions;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

internal sealed record CapturedWord(string Text, Rect Bounds, CapturedWord? SourceWord = null, int SourceStart = 0);
// Kept only for the lifetime of the active lookup; never written to diagnostics or disk.
internal sealed record CapturedDesktop(byte[] Pixels, int Width, int Height);
internal sealed record CapturedLine(CapturedWord[] Words)
{
    internal Rect Bounds => new(Words.Min(w => w.Bounds.Left), Words.Min(w => w.Bounds.Top), Words.Max(w => w.Bounds.Right), Words.Max(w => w.Bounds.Bottom));
    internal string Text => string.Join(" ", Words.Select(w => w.Text));
}
internal sealed record LookupContext(string Word, string Text, int TargetStart = -1)
{
    // The provider contract retains its legacy sentence/block fields; both carry
    // the same complete group used by the activation container and Context.
    internal Lexnip.Connection.LookupSample Sample => new(Word, Text, Text);
}
internal sealed record OcrSnapshot(CapturedLine[] Lines, int ImageWidth, int ImageHeight, double CaptureMs, double OcrMs, double TotalMs)
{
    internal CapturedDesktop? Desktop { get; init; }
    internal CapturedWord[] Words => Lines.SelectMany(l => l.Words).ToArray();
    readonly Lazy<CapturedWord[]> lookupTargets = new(() => OcrLookupTargets.Create(Lines));
    internal CapturedWord[] LookupTargets => lookupTargets.Value;
    internal CapturedWord? SelectionTarget(Point point, int padding = 3)
    {
        CapturedWord? nearest = null;
        long nearestDistance = long.MaxValue;
        foreach (var target in LookupTargets)
        {
            var bounds = target.Bounds;
            // Actual word pixels always win over a neighbor's added margin.
            if (bounds.Contains(point)) return target;
            if (point.X < bounds.Left - padding || point.X >= bounds.Right + padding ||
                point.Y < bounds.Top - padding || point.Y >= bounds.Bottom + padding) continue;
            int dx = Math.Max(0, Math.Max(bounds.Left - point.X, point.X - (bounds.Right - 1)));
            int dy = Math.Max(0, Math.Max(bounds.Top - point.Y, point.Y - (bounds.Bottom - 1)));
            long distance = (long)dx * dx + (long)dy * dy;
            if (distance < nearestDistance) { nearest = target; nearestDistance = distance; }
        }
        return nearest;
    }
    internal CapturedLine[][] Blocks
    {
        get
        {
            var blocks = new List<CapturedLine[]>();
            int first = 0;
            for (int next = 1; next <= Lines.Length; next++)
                if (next == Lines.Length || !Joins(Lines[next - 1], Lines[next]))
                { blocks.Add(Lines[first..next]); first = next; }
            return blocks.ToArray();
        }
    }
    // A geometric paragraph heuristic: adjacent aligned lines; large vertical gaps,
    // separate columns, and numbered choices form boundaries. It invents no text.
    internal LookupContext Context(CapturedWord target)
    {
        var source = target.SourceWord ?? target;
        var group = Blocks.FirstOrDefault(b => b.Any(l => l.Words.Contains(source))) ??
            throw new ArgumentException("Word is outside snapshot");
        var blockWords = group.SelectMany(l => l.Words).ToArray();
        int wordIndex = Array.IndexOf(blockWords, source);
        string word = CleanWord(target.Text);
        int targetStart = blockWords[..wordIndex].Sum(w => w.Text.Length + 1) + target.SourceStart +
            target.Text.IndexOf(word, StringComparison.Ordinal);
        return new(word, Join(blockWords), targetStart);
    }
    static bool Joins(CapturedLine previous, CapturedLine next)
    {
        var a = previous.Bounds; var b = next.Bounds;
        double height = Math.Max(a.Height, b.Height);
        double gap = b.Top - a.Bottom;
        bool choice = Regex.IsMatch(next.Words[0].Text, @"^\d+[.)]$");
        return !choice && gap >= -height * .25 && gap <= height * .85 &&
            Math.Abs(a.Left - b.Left) <= height * 3 && Math.Min(a.Right, b.Right) > Math.Max(a.Left, b.Left);
    }
    static string Join(CapturedWord[] words) => string.Join(" ", words.Select(w => w.Text));
    internal static string CleanWord(string text) => Regex.Replace(text, @"^[^\p{L}]+|[^\p{L}]+$", "");
    internal static bool IsLookupTarget(string text) => Regex.IsMatch(CleanWord(text), @"^[A-Za-z]+(?:['’-][A-Za-z]+)*$");
    internal static Rect Map(Windows.Foundation.Rect rect, Rect monitor, int imageWidth, int imageHeight) => new(
        monitor.Left + (int)Math.Floor(rect.X * monitor.Width / imageWidth),
        monitor.Top + (int)Math.Floor(rect.Y * monitor.Height / imageHeight),
        monitor.Left + (int)Math.Ceiling((rect.X + rect.Width) * monitor.Width / imageWidth),
        monitor.Top + (int)Math.Ceiling((rect.Y + rect.Height) * monitor.Height / imageHeight));
}
