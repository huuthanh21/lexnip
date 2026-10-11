using Lexnip.Connection;
using Lexnip.OverlayPrototype;
using System.Diagnostics;
using static Lexnip.OverlayPrototype.Native;

namespace Lexnip.App;

internal sealed partial record LookupState
{
    internal string? Translation { get; init; }
    internal bool IsTranslationLoading { get; init; }
    internal string? TranslationError { get; init; }
}

internal interface ITranslationProvider
{
    Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct);
}

internal sealed class ChatGptTranslationProvider(ChatGptConnection connection) : ITranslationProvider
{
    public Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct) =>
        connection.TranslateAsync(sample, ct: ct, model: "gpt-6.1-sol", reasoningEffort: "low");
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
        LookupContext context;
        ITranslationProvider provider;
        long lookupGeneration, request;
        CancellationToken token;
        lock (sync)
        {
            if (!state.IsOpen || state.Context is null || state.IsTranslationLoading) return Task.CompletedTask;
            context = state.Context;
            provider = TranslationProvider ?? throw new InvalidOperationException("Translation is not configured.");
            translationCancellation?.Cancel(); translationCancellation?.Dispose();
            translationCancellation = new(); token = translationCancellation.Token;
            lookupGeneration = generation; request = ++translationRequest;
            Publish(state with { IsTranslationLoading = true, TranslationError = null });
        }
        return CompleteTranslationAsync(provider, context, lookupGeneration, request, token);
    }

    async Task CompleteTranslationAsync(ITranslationProvider provider, LookupContext context, long lookupGeneration, long request, CancellationToken ct)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var sample = new LookupSample(context.Word, context.Sentence, context.Block);
            var result = await provider.TranslateAsync(sample, ct);
            var translation = result.Text.Trim();
            if (translation.Length == 0) throw new ConnectionFailure("inference", "empty_translation", "ChatGPT returned no translation. Retry.");
            lock (sync)
            {
                if (!CurrentTranslation(lookupGeneration, request)) return;
                Publish(state with { IsTranslationLoading = false, Translation = translation, TranslationError = null });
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
                    HttpRequestException => "Could not reach ChatGPT. Check your connection and Retry translation.",
                    OperationCanceledException => "Sentence translation timed out. Retry translation.",
                    _ => "Sentence translation could not complete. Retry translation."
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
    internal Rect TranslationBounds;
    internal Rect TranslationRetryBounds;

    partial void InitializeTranslation()
    {
        TranslationBounds = new(Panel.Left + 16, Panel.Bottom - 190, Panel.Right - 16, Panel.Bottom - 86);
        TranslationRetryBounds = new(Panel.Left + 16, Panel.Bottom - 70, Panel.Left + 150, Panel.Bottom - 16);
    }

    partial void TranslationClick(Point local, ref bool handled)
    {
        UpdateTranslationBounds();
        if (ViewState.TranslationError is not null && TranslationRetryBounds.Contains(local))
        { handled = true; _ = controller.RetryTranslationAsync(); return; }
        if (ViewState.Context is null || !TranslationBounds.Contains(local)) return;
        handled = true;
        if (!ViewState.IsTranslationLoading && ViewState.Translation is null && ViewState.TranslationError is null)
            _ = controller.TranslateAsync();
    }

    partial void PaintTranslation(nint dc)
    {
        UpdateTranslationBounds();
        if (ViewState.Context is null) return;
        string label = ViewState.IsTranslationLoading ? "Translating to Vietnamese…" :
            ViewState.TranslationError is not null ? ViewState.TranslationError :
            ViewState.Translation is not null ? "Vietnamese\n" + ViewState.Translation : "Translate sentence → Vietnamese";
        ScrollBox(dc, TranslationBounds, label, ViewState.TranslationError is null ? 0x0042382DU : 0x00624B2EU, true);
        if (ViewState.TranslationError is not null) Box(dc, TranslationRetryBounds, "Retry translation", 0x00624B2EU);
    }

    void UpdateTranslationBounds()
    {
        bool expanded = ViewState.IsTranslationLoading || ViewState.Translation is not null || ViewState.TranslationError is not null;
        int bottom = RetryBounds.Top - (int)(12 * Scale);
        int available = Math.Max(0, bottom - Panel.Top);
        int height = Math.Min((int)((expanded ? 220 : 104) * Scale), available / 2);
        TranslationBounds = new(Panel.Left + 16, bottom - height, Panel.Right - 16, bottom);
        TranslationRetryBounds = new(Math.Max(Panel.Left + Panel.Width / 2 + 8, Panel.Right - (int)(210 * Scale)), RetryBounds.Top, Panel.Right - 16, RetryBounds.Bottom);
    }

    private partial int TranslationExtraHeight() => ViewState.Context is null ? 0 :
        (ViewState.IsTranslationLoading || ViewState.Translation is not null || ViewState.TranslationError is not null) ? 300 : 120;

    private partial int TranslationContentBottom(int fallback)
    {
        UpdateTranslationBounds();
        return ViewState.Context is null ? fallback : TranslationBounds.Top - (int)(12 * Scale);
    }
}

internal sealed partial class LexnipApplication
{
    partial void InitializeTranslation()
    {
        if (Controller is not null && Connection is not null)
            Controller.TranslationProvider = new ChatGptTranslationProvider(Connection);
    }
}
