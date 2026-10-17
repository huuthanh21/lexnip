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
            var result = await provider.TranslateAsync(context.Sample with { TargetStart = context.TargetStart }, ct);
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
    internal Rect TranslationBounds => Layout.Translation;
    internal Rect TranslationRetryBounds => Layout.TranslationRetry;

    partial void TranslationClick(Point local, ref bool handled)
    {
        if (ViewState.TranslationError is not null && TranslationRetryBounds.Contains(local))
        { handled = true; _ = controller.RetryTranslationAsync(); return; }
        if (ViewState.Context is null || !TranslationBounds.Contains(local)) return;
        handled = true;
        if (!ViewState.IsTranslationLoading && ViewState.Translation is null && ViewState.TranslationError is null)
            _ = controller.TranslateAsync();
    }

    partial void PaintTranslation(nint dc)
    {
        if (ViewState.Context is null) return;
        if (!ViewState.IsTranslationLoading && ViewState.Translation is null && ViewState.TranslationError is null)
        {
            var area = TranslationBounds;
            if (area.Contains(hover)) textRenderer.Rounded(dc, area, palette.Card, null, (float)(4 * Scale));
            var label = new Rect(area.Left + Px(4), area.Top, area.Right - Px(36), area.Bottom);
            Text(dc, label, "Translation", 14, 400, palette.Text, 0x4 | 0x20);
            var icon = new Rect(area.Right - Px(28), area.Top, area.Right - Px(12), area.Bottom);
            textRenderer.Draw(dc, icon, "\uE794", (float)(16 * Scale), 400, palette.Text, 0x1 | 0x4 | 0x20, symbol: true);
            return;
        }
        ScrollRuns(dc, Layout.Translated!);
        if (ViewState.TranslationError is not null) ButtonBox(dc, TranslationRetryBounds, "Retry translation", true);
    }

    List<TextRun> TranslationRuns() => [new("Vietnamese", 12, 400, palette.Secondary, 6),
        new(ViewState.IsTranslationLoading ? "Translating…" : ViewState.TranslationError ?? ViewState.Translation!, 14, 400, ViewState.TranslationError is null ? palette.Text : palette.Error,
            Highlight: ViewState.IsTranslationLoading || ViewState.TranslationError is not null ? null : ViewState.TranslationHighlight)];

    int TranslationPreferredHeight(int width)
    {
        palette ??= OverlayPalette.SystemTheme();
        return Math.Clamp((int)Math.Ceiling(MeasureRuns(TranslationRuns(), Math.Max(1, width - Px(112))).Sum() / Scale) + 30, 64, 200);
    }
    private partial int TranslationExtraHeight(int width) => ViewState.Context is null ? 0 :
        (ViewState.IsTranslationLoading || ViewState.Translation is not null || ViewState.TranslationError is not null) ? TranslationPreferredHeight(width) - 12 : 44;
}

public sealed partial class LexnipApplication
{
    partial void InitializeTranslation()
    {
        if (Controller is not null && languageProvider is not null)
            Controller.TranslationProvider = languageProvider;
    }
}
