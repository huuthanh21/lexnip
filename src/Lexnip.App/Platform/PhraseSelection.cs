using System.Text.RegularExpressions;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

// Keep the anchor and reading order fixed for the lifetime of one gesture.
internal sealed class PhraseSelection
{
    const int MaxWords = 15;
    readonly OcrParagraph paragraph;
    readonly CapturedWord[] words;
    readonly int anchor;
    CapturedWord endpoint;
    internal CapturedWord Target { get; private set; }

    public PhraseSelection(OcrSnapshot snapshot, CapturedWord start)
    {
        paragraph = snapshot.Groups.First(g => g.Contains(start.SourceWord ?? start));
        words = snapshot.LookupTargets.Where(w => paragraph.Contains(w.SourceWord ?? w)).OrderBy(Start).ToArray();
        anchor = Array.FindIndex(words, w => ReferenceEquals(w, start));
        Target = endpoint = start;
    }

    int Start(CapturedWord word) => paragraph.SourceStart(word.SourceWord ?? word) + word.SourceStart +
        word.Text.IndexOf(OcrSnapshot.CleanWord(word.Text), StringComparison.Ordinal);
    int End(CapturedWord word) => Start(word) + OcrSnapshot.CleanWord(word.Text).Length;

    internal bool Extend(CapturedWord? hit)
    {
        if (hit is null || ReferenceEquals(hit, endpoint)) return false;
        endpoint = hit;
        int index = Array.FindIndex(words, w => ReferenceEquals(w, hit));
        if (index < 0)
        {
            var bounds = hit.Bounds;
            bool before = bounds.Bottom <= paragraph.Bounds.Top ||
                (bounds.Top < paragraph.Bounds.Bottom && bounds.Right <= paragraph.Bounds.Left);
            index = before ? 0 : words.Length - 1;
        }
        int direction = Math.Sign(index - anchor);
        index = anchor + direction * Math.Min(Math.Abs(index - anchor), MaxWords - 1);
        // Interior numbers and non-selectable words also count toward the limit.
        while (index != anchor)
        {
            int left = Start(words[Math.Min(index, anchor)]), right = End(words[Math.Max(index, anchor)]);
            if (Regex.Count(paragraph.Text.AsSpan(left, right - left), @"[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*") <= MaxWords) break;
            index -= direction;
        }
        if (index == anchor) { Target = words[anchor]; return true; }
        var first = words[Math.Min(index, anchor)];
        var last = words[Math.Max(index, anchor)];
        int start = Start(first), end = End(last);
        var rows = new List<Rect>();
        foreach (var line in paragraph.Lines)
        {
            var a = line.Words[0]; var b = line.Words[^1];
            int lineStart = paragraph.SourceStart(a), lineEnd = paragraph.SourceStart(b) + b.Text.Length;
            if (lineEnd <= start || lineStart >= end) continue;
            var box = line.Bounds;
            rows.Add(new(start >= lineStart ? first.Bounds.Left : box.Left, box.Top,
                end <= lineEnd ? last.Bounds.Right : box.Right, box.Bottom));
        }
        var source = first.SourceWord ?? first;
        Target = new(paragraph.Text[start..end], new(rows.Min(r => r.Left), rows.Min(r => r.Top),
            rows.Max(r => r.Right), rows.Max(r => r.Bottom)), source, start - paragraph.SourceStart(source))
            { SelectionBounds = rows.ToArray() };
        return true;
    }
}
