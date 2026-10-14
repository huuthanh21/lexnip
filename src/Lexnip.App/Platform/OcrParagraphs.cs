using System.Text;
using System.Text.RegularExpressions;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

// Source identities and offsets are frozen together with paragraph membership.
internal sealed class OcrParagraph
{
    internal CapturedLine[] Lines { get; }
    internal string Text { get; }
    internal Rect Bounds { get; }
    readonly Dictionary<CapturedWord, int> starts = new(ReferenceEqualityComparer.Instance);

    internal OcrParagraph(CapturedLine[] lines)
    {
        Lines = lines;
        Bounds = new(lines.Min(l => l.Bounds.Left), lines.Min(l => l.Bounds.Top),
            lines.Max(l => l.Bounds.Right), lines.Max(l => l.Bounds.Bottom));
        var text = new StringBuilder();
        foreach (var word in lines.SelectMany(l => l.Words))
        {
            if (text.Length > 0) text.Append(' ');
            starts.Add(word, text.Length);
            text.Append(word.Text);
        }
        Text = text.ToString();
    }

    internal bool Contains(CapturedWord source) => starts.ContainsKey(source);
    internal int SourceStart(CapturedWord source) => starts[source];
}

internal static class OcrParagraphs
{
    internal static OcrParagraph[] Create(CapturedLine[] source)
    {
        var lines = source.Where(l => l.Words.Length > 0)
            .OrderBy(l => l.Bounds.Top).ThenBy(l => l.Bounds.Left).ToArray();
        // Repeated short cells across a row describe a table/list, not prose columns.
        // Keep each cell's context independent (for example Explorer name/date/type).
        var cells = lines.Select(line => lines.Count(peer =>
        {
            var a = line.Bounds; var b = peer.Bounds;
            double height = Math.Max(a.Height, b.Height);
            return !ReferenceEquals(line, peer) && a.Width <= height * 12 && b.Width <= height * 12 &&
                Math.Abs((a.Top + a.Bottom) / 2d - (b.Top + b.Bottom) / 2d) <= height * .4 &&
                (b.Left - a.Right > height || a.Left - b.Right > height);
        }) >= 2).ToArray();
        var membership = new int[lines.Length];
        var groups = new List<List<CapturedLine>>();
        for (int next = 0; next < lines.Length; next++)
        {
            int previous = -1;
            double nearest = double.MaxValue;
            if (!cells[next] && !Regex.IsMatch(lines[next].Text, @"^\d+[.)](?:\s|\p{L})"))
                for (int candidate = 0; candidate < next; candidate++)
                {
                    if (cells[candidate]) continue;
                    var a = lines[candidate].Bounds; var b = lines[next].Bounds;
                    double height = Math.Max(a.Height, b.Height);
                    double gap = b.Top - a.Bottom;
                    // Search the same spatial column rather than the preceding OCR result.
                    // Vertical overlap is a separate row/column, never a wrapped continuation.
                    if (gap < -height * .25 || gap > height * .85 ||
                        Math.Abs(a.Left - b.Left) > height * 3 ||
                        Math.Min(a.Right, b.Right) <= Math.Max(a.Left, b.Left)) continue;
                    double distance = Math.Abs(gap) + Math.Abs(a.Left - b.Left) * .1;
                    if (distance < nearest) { nearest = distance; previous = candidate; }
                }
            if (previous < 0)
            {
                membership[next] = groups.Count;
                groups.Add([lines[next]]);
            }
            else
            {
                membership[next] = membership[previous];
                groups[membership[next]].Add(lines[next]);
            }
        }
        return groups.Select(lines => new OcrParagraph(lines.ToArray())).ToArray();
    }
}
