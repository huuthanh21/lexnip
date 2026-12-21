using System.Diagnostics;
using System.Globalization;
using Lexnip.Connection;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal interface IMonitorCapture
{
    Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct);
    Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct, Action? onFrameCaptured) => CaptureAsync(cursor, ct);
    Task<OcrSnapshot> CaptureSelectionAsync(Point monitorPoint, CancellationToken ct, Action? onFrameCaptured) => CaptureAsync(monitorPoint, ct);
}
internal interface IDefinitionProvider
{ Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct); }
internal enum LookupMode { Closed, Direct, Selection }
internal sealed partial record LookupState(long Generation, LookupMode Mode, bool IsLoading = false,
    OcrSnapshot? Snapshot = null, LookupContext? Context = null, string Meaning = "",
    WordDefinition? Definition = null, string? Error = null, double? FirstMeaningMs = null,
    CapturedWord? SelectedTarget = null)
{
    internal bool IsOpen => Mode != LookupMode.Closed;
    internal CultureInfo TranslationLanguage { get; init; } = CultureInfo.GetCultureInfo("vi");
    internal LookupSample Sample => Context!.Sample with { SourceApplication = SourceApplication, TranslationLanguage = TranslationLanguage.Name };
    internal LookupApplication? SourceApplication { get; init; }
}

// One request lifetime owns the capture, definition and translation.
// Consumers receive immutable state. Replaced/closed lifetimes can never publish again.
internal sealed partial class LookupController(IMonitorCapture capture, IDefinitionProvider provider) : IDisposable
{
    readonly object sync = new();
    CancellationTokenSource? lifetime;
    bool disposed;
    long generation;
    Point lastCursor;
    Stopwatch clock = new();
    LookupState state = new(0, LookupMode.Closed);
    internal CultureInfo TranslationLanguage { get; set; } = CultureInfo.GetCultureInfo("vi");
    internal LookupState State { get { lock (sync) return state; } }
    internal event Action<LookupState>? Changed;
    internal static bool IsLookupTarget(string text) => OcrSnapshot.IsLookupTarget(text);
    internal Task ActivateAsync(Point cursor, bool selectionOnly = false, Action? onFrameCaptured = null, LookupApplication? sourceApplication = null)
    {
        lock (sync)
        {
            if (disposed) return Task.CompletedTask;
            Cancel(); lastCursor = cursor; clock = Stopwatch.StartNew();
            lifetime = new();
            Publish(new(++generation, selectionOnly ? LookupMode.Selection : LookupMode.Direct, IsLoading: true)
                { SourceApplication = sourceApplication, TranslationLanguage = TranslationLanguage });
            return CaptureAsync(generation, cursor, selectionOnly, lifetime.Token, onFrameCaptured);
        }
    }
    async Task CaptureAsync(long request, Point cursor, bool selectionOnly, CancellationToken ct, Action? onFrameCaptured)
    {
        try
        {
            var snapshot = selectionOnly ? await capture.CaptureSelectionAsync(cursor, ct, onFrameCaptured) : await capture.CaptureAsync(cursor, ct, onFrameCaptured);
            var target = selectionOnly ? null : snapshot.LookupTargets.FirstOrDefault(w => w.Bounds.Contains(cursor) &&
                IsLookupTarget(w.Text));
            lock (sync)
            {
                if (!Current(request)) return;
                AppEvidence.Write("activation-ready", $"generation={request}; activationTotalMs={clock.Elapsed.TotalMilliseconds:F1}; engine={snapshot.Stages?.Engine ?? "fixture"}; targets={snapshot.LookupTargets.Length}");
                if (target is null) { Publish(state with { Mode = LookupMode.Selection, IsLoading = false, Snapshot = snapshot }); return; }
                Publish(state with { Snapshot = snapshot, Context = snapshot.Context(target), SelectedTarget = target });
            }
            await DefineAsync(request, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception error) { Failure(request, error); }
    }
    async Task DefineAsync(long request, CancellationToken ct)
    {
        LookupSample sample;
        lock (sync) { if (!Current(request)) return; sample = state.Sample; }
        var stream = new DefinitionStream();
        try
        {
            var result = await provider.DefineAsync(sample, chunk =>
            {
                lock (sync)
                {
                    if (!Current(request)) return;
                    var meaning = stream.Append(chunk);
                    if (meaning.Length == 0 || meaning == state.Meaning) return;
                    Publish(state with { Meaning = meaning, FirstMeaningMs = state.FirstMeaningMs ?? clock.Elapsed.TotalMilliseconds });
                }
            }, ct);
            lock (sync)
            {
                if (!Current(request)) return;
                if (result.Definition is null) throw new ConnectionFailure("inference", "invalid_definition_format", "The definition could not be validated. Retry.");
                Publish(state with { IsLoading = false, Definition = result.Definition, Meaning = result.Definition.Definition,
                    FirstMeaningMs = state.FirstMeaningMs ?? clock.Elapsed.TotalMilliseconds });
                AppEvidence.Write("definition-complete", $"generation={request}; firstMeaningMs={state.FirstMeaningMs:F1}; completeMs={clock.Elapsed.TotalMilliseconds:F1}; model={result.Model}; targetMet={state.FirstMeaningMs <= 3000}");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception error) { Failure(request, error); }
    }
    internal Task RetryAsync(bool allowRecapture = true, Action? onFrameCaptured = null)
    {
        lock (sync)
        {
            if (!state.IsOpen) return Task.CompletedTask;
            if (state.Context is null)
                return allowRecapture ? ActivateAsync(lastCursor, selectionOnly: state.Mode == LookupMode.Selection, onFrameCaptured, state.SourceApplication) : Task.CompletedTask;
            Cancel(); lifetime = new(); clock = Stopwatch.StartNew();
            Publish(state with { Generation = ++generation, IsLoading = true, Error = null, Meaning = "", Definition = null, FirstMeaningMs = null, IsTranslationLoading = false });
            return DefineAsync(generation, lifetime.Token);
        }
    }
    void Failure(long request, Exception error)
    {
        lock (sync)
        {
            if (!Current(request)) return;
            var guidance = error switch
            {
                ConnectionFailure failure => failure.Message,
                HttpRequestException => "Could not reach the provider. Check your connection and Retry.",
                OperationCanceledException => "The request timed out. Retry.",
                _ => "Lookup could not complete. Retry or activate again."
            };
            Publish(state with { IsLoading = false, Meaning = "", Definition = null, Error = guidance });
            AppEvidence.Write("lookup-failure", $"generation={request}; kind={(error is ConnectionFailure f ? f.Category + "/" + f.Code : error.GetType().Name)}");
        }
    }
    bool Current(long request) => !disposed && state.IsOpen && request == generation;
    void Publish(LookupState value) { var previousGeneration = state.Generation; state = value; TranslationLookupChanged(value, previousGeneration); Changed?.Invoke(value); }
    void Cancel() { lifetime?.Cancel(); lifetime?.Dispose(); lifetime = null; }
    partial void TranslationLookupChanged(LookupState value, long previousGeneration);
    internal void Dismiss()
    { lock (sync) { if (disposed) return; Cancel(); Publish(new(++generation, LookupMode.Closed)); } }
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true; Cancel(); Publish(new(++generation, LookupMode.Closed));
        }
    }
}

internal static class AppEvidence
{
    internal static string Path => AppProfile.LogPath;
    internal static void Write(string kind, string detail)
    { lock (typeof(AppEvidence)) { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!); File.AppendAllText(Path, $"{DateTimeOffset.Now:O} {kind}: {detail}\n"); } }
}
