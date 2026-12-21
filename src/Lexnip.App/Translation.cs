using Lexnip.Connection;
using Lexnip.App.Platform;
using System.Diagnostics;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial record LookupState
{
    internal string? Translation { get; init; }
    internal TranslationHighlight? TranslationHighlight { get; init; }
    internal bool IsTranslationLoading { get; init; }
    internal string? TranslationError { get; init; }
}

internal interface ITranslationProvider
{
    Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct);
}

internal sealed partial class LookupController
{
    internal ITranslationProvider? TranslationProvider { get; set; }
    CancellationTokenSource? translationCancellation;
    long translationRequest;

    internal Task TranslateAsync() => StartTranslationAsync();
    internal Task RetryTranslationAsync() => StartTranslationAsync();

    Task StartTranslationAsync()
    {
        LookupSample sample;
        ITranslationProvider provider;
        long lookupGeneration, request;
        CancellationToken token;
        lock (sync)
        {
            if (!state.IsOpen || state.Context is null || state.IsTranslationLoading) return Task.CompletedTask;
            sample = state.Context.Sample with { TargetStart = state.Context.TargetStart, SourceApplication = state.SourceApplication };
            provider = TranslationProvider ?? throw new InvalidOperationException("Translation is not configured.");
            translationCancellation?.Cancel(); translationCancellation?.Dispose();
            translationCancellation = new(); token = translationCancellation.Token;
            lookupGeneration = generation; request = ++translationRequest;
            Publish(state with { IsTranslationLoading = true, TranslationError = null });
        }
        return CompleteTranslationAsync(provider, sample, lookupGeneration, request, token);
    }

    async Task CompleteTranslationAsync(ITranslationProvider provider, LookupSample sample, long lookupGeneration, long request, CancellationToken ct)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var result = await provider.TranslateAsync(sample, ct);
            var translation = result.Text.Trim();
            if (translation.Length == 0) throw new ConnectionFailure("inference", "empty_translation", "The provider returned no translation. Retry.");
            lock (sync)
            {
                if (!CurrentTranslation(lookupGeneration, request)) return;
                Publish(state with { IsTranslationLoading = false, Translation = translation, TranslationHighlight = result.TranslationHighlight, TranslationError = null });
                AppEvidence.Write("translation-complete", $"generation={lookupGeneration}; request={request}; elapsedMs={timer.Elapsed.TotalMilliseconds:F1}; chars={translation.Length}; model={result.Model}; effort={result.ReasoningEffort}");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception error)
        {
            lock (sync)
            {
                if (!CurrentTranslation(lookupGeneration, request)) return;
                var guidance = error switch
                {
                    ConnectionFailure failure => failure.Message,
                    HttpRequestException => "Could not reach the provider. Check your connection and Retry translation.",
                    OperationCanceledException => "Translation timed out. Retry translation.",
                    _ => "Translation could not complete. Retry translation."
                };
                Publish(state with { IsTranslationLoading = false, TranslationError = guidance });
                AppEvidence.Write("translation-failure", $"generation={lookupGeneration}; request={request}; elapsedMs={timer.Elapsed.TotalMilliseconds:F1}; kind={(error is ConnectionFailure f ? f.Category + "/" + f.Code : error.GetType().Name)}");
            }
        }
    }

    bool CurrentTranslation(long lookupGeneration, long request) =>
        state.IsOpen && generation == lookupGeneration && translationRequest == request;

    partial void TranslationLookupChanged(LookupState value, long previousGeneration)
    {
        if (!value.IsOpen || value.Generation != previousGeneration)
        {
            translationCancellation?.Cancel(); translationCancellation?.Dispose(); translationCancellation = null;
            translationRequest++;
        }
    }
}

internal sealed partial class DefinitionOverlay
{
    const string TranslateContextLabel = "Translate context";
    const string TranslateToVietnameseLabel = "Translate to Vietnamese";
    internal Rect TranslationBounds => Layout.Translation;
    internal Rect TranslationRetryBounds => Layout.TranslationRetry;

    string MeaningFooterLabel() =>
        ViewState.Translation is not null ? "View context translation" :
        ViewState.IsTranslationLoading ? "Translating context…" :
        ViewState.TranslationError is not null ? "View translation error" :
        TranslateContextLabel;

    partial void TranslationClick(Point local, ref bool handled)
    {
        if (ViewState.TranslationError is not null && TranslationRetryBounds.Contains(local))
        {
            handled = true;
            ActiveTab = DefinitionTab.Context;
            ContentOffset = 0;
            _ = controller.RetryTranslationAsync();
            LayoutPanel();
            InvalidateRect(Hwnd, 0, false);
            return;
        }
        if (ViewState.Context is null || !TranslationBounds.Contains(local)) return;
        handled = true;
        bool switchToContext = EffectiveTab() != DefinitionTab.Context;
        if (switchToContext)
        {
            ActiveTab = DefinitionTab.Context;
            ContentOffset = 0;
        }
        if (!ViewState.IsTranslationLoading && ViewState.Translation is null && ViewState.TranslationError is null)
            _ = controller.TranslateAsync();
        if (switchToContext)
        {
            LayoutPanel();
            InvalidateRect(Hwnd, 0, false);
        }
    }
}

public sealed partial class LexnipApplication
{
    partial void InitializeTranslation()
    {
        if (Controller is not null && languageProvider is not null)
            Controller.TranslationProvider = languageProvider;
    }
}
