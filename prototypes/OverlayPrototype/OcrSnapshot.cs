using System.Text.RegularExpressions;
using static Lexnip.OverlayPrototype.Native;

namespace Lexnip.OverlayPrototype;

internal sealed record CapturedWord(string Text, Rect Bounds);
internal sealed record CapturedLine(CapturedWord[] Words)
{
    internal Rect Bounds => new(Words.Min(w => w.Bounds.Left), Words.Min(w => w.Bounds.Top), Words.Max(w => w.Bounds.Right), Words.Max(w => w.Bounds.Bottom));
    internal string Text => string.Join(" ", Words.Select(w => w.Text));
}
internal sealed record LookupContext(string Word, string Sentence, string Block, bool BlockFallback);
internal sealed record OcrSnapshot(CapturedLine[] Lines, int ImageWidth, int ImageHeight, double CaptureMs, double OcrMs, double TotalMs)
{
    internal CapturedWord[] Words => Lines.SelectMany(l => l.Words).ToArray();
    // A geometric paragraph heuristic: adjacent aligned lines; large vertical gaps,
    // separate columns, and numbered choices form boundaries. It invents no text.
    internal LookupContext Context(CapturedWord target)
    {
        int index = Array.FindIndex(Lines, l => l.Words.Contains(target));
        if (index < 0) throw new ArgumentException("Word is outside snapshot");
        int first = index, last = index;
        while (first > 0 && Joins(Lines[first - 1], Lines[first])) first--;
        while (last + 1 < Lines.Length && Joins(Lines[last], Lines[last + 1])) last++;
        var blockWords = Lines[first..(last + 1)].SelectMany(l => l.Words).ToArray();
        int wordIndex = Array.IndexOf(blockWords, target);
        string block = Join(blockWords);
        int start = wordIndex, end = wordIndex;
        while (start > 0 && !EndsSentence(blockWords[start - 1].Text)) start--;
        while (end < blockWords.Length - 1 && !EndsSentence(blockWords[end].Text)) end++;
        // Require a captured end mark. A fragment at the block's end is ambiguous.
        bool fallback = !EndsSentence(blockWords[end].Text);
        return new(CleanWord(target.Text), fallback ? block : Join(blockWords[start..(end + 1)]), block, fallback);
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
    static bool EndsSentence(string text)
    {
        string clean = text.TrimEnd('"', '\'', '”', '’', ')', ']');
        if (!Regex.IsMatch(clean, @"[.!?]$")) return false;
        return !Regex.IsMatch(clean, @"^(Mr|Mrs|Ms|Dr|St|Prof|etc|e\.g|i\.e)\.$", RegexOptions.IgnoreCase) && !Regex.IsMatch(clean, @"^[A-Z]\.$");
    }
    static string Join(CapturedWord[] words) => string.Join(" ", words.Select(w => w.Text));
    internal static string CleanWord(string text) => Regex.Replace(text, @"^[^\p{L}]+|[^\p{L}]+$", "");
    internal static Rect Map(Windows.Foundation.Rect rect, Rect monitor, int imageWidth, int imageHeight) => new(
        monitor.Left + (int)Math.Floor(rect.X * monitor.Width / imageWidth),
        monitor.Top + (int)Math.Floor(rect.Y * monitor.Height / imageHeight),
        monitor.Left + (int)Math.Ceiling((rect.X + rect.Width) * monitor.Width / imageWidth),
        monitor.Top + (int)Math.Ceiling((rect.Y + rect.Height) * monitor.Height / imageHeight));
}
