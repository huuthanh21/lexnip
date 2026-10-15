using System.Text.RegularExpressions;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App.Platform;

internal sealed record OcrPoint(double X, double Y);
internal sealed record OcrCharacter(string Text, int SourceStart, int TimeStep, float Confidence, OcrPoint[] Corners);
internal sealed record CapturedWord(string Text, Rect Bounds, CapturedWord? SourceWord = null, int SourceStart = 0)
{
    internal OcrCharacter[]? Alignment { get; init; }
}
internal sealed record OcrStages(string Engine, string Detector, string Recognizer, string ExecutionPath,
    double ModelLoadMs, double PreparationMs, double DetectionMs, double RecognitionMs,
    double GeometryMs, double GroupingMs, double LookupTargetsMs, int DetectedRegions, int RecognizedRegions)
{
    internal double IntegrityMs { get; init; }
    internal double MetadataMs { get; init; }
    internal double RuntimeSetupMs { get; init; }
    internal double DetectorLoadMs { get; init; }
    internal double RecognizerLoadMs { get; init; }
    internal double RecognitionInferenceMs { get; init; }
    internal double DecodeMs { get; init; }
    internal int RecognitionBatches { get; init; }
    internal long RecognitionInputFloats { get; init; }
    internal long RecognitionOutputBytes { get; init; }
    internal int RecognitionRegions { get; init; }
    internal bool CursorFiltered { get; init; }
    internal bool CursorFallback { get; init; }
    internal string RecognitionExecutionPath { get; init; } = "CPU";
    internal int DetectorTarget { get; init; }
    internal float RegionThreshold { get; init; }
    internal float BitmapThreshold { get; init; }
    internal float RecognitionThreshold { get; init; }
    internal double CleanupMs { get; init; }
    internal double FailedAttemptMs { get; init; }
    internal int FallbackCount { get; init; }
    internal string? FailureCategory { get; init; }
    internal string? FailureStage { get; init; }
}
// Kept only for the lifetime of the active lookup; never written to diagnostics or disk.
internal sealed record CapturedDesktop(byte[] Pixels, int Width, int Height);
internal sealed record CapturedLine(CapturedWord[] Words)
{
    internal float? DetectorConfidence { get; init; }
    internal float? RecognitionConfidence { get; init; }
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
    internal OcrStages? Stages { get; init; }
    internal CapturedWord[] Words => Lines.SelectMany(l => l.Words).ToArray();
    readonly Lazy<CapturedWord[]> lookupTargets = new(() => OcrLookupTargets.Create(Lines));
    internal CapturedWord[] LookupTargets => lookupTargets.Value;
    readonly Lazy<OcrParagraph[]> groups = new(() => OcrParagraphs.Create(Lines));
    internal OcrParagraph[] Groups => groups.Value;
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
    internal CapturedLine[][] Blocks => Groups.Select(group => group.Lines).ToArray();
    internal LookupContext Context(CapturedWord target)
    {
        var source = target.SourceWord ?? target;
        var group = Groups.FirstOrDefault(group => group.Contains(source)) ??
            throw new ArgumentException("Word is outside snapshot");
        string word = CleanWord(target.Text);
        int targetStart = group.SourceStart(source) + target.SourceStart +
            target.Text.IndexOf(word, StringComparison.Ordinal);
        return new(word, group.Text, targetStart);
    }
    internal static string CleanWord(string text) => Regex.Replace(text, @"^[^\p{L}]+|[^\p{L}]+$", "");
    internal static bool IsLookupTarget(string text) => Regex.IsMatch(CleanWord(text), @"^[A-Za-z]+(?:['’-][A-Za-z]+)*$");
    internal static Rect Map(Windows.Foundation.Rect rect, Rect monitor, int imageWidth, int imageHeight) => new(
        monitor.Left + (int)Math.Floor(rect.X * monitor.Width / imageWidth),
        monitor.Top + (int)Math.Floor(rect.Y * monitor.Height / imageHeight),
        monitor.Left + (int)Math.Ceiling((rect.X + rect.Width) * monitor.Width / imageWidth),
        monitor.Top + (int)Math.Ceiling((rect.Y + rect.Height) * monitor.Height / imageHeight));
}
