using Lexnip.Connection;
using Lexnip.App.Platform;
using System.Diagnostics;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout, string operation)
    {
        var timer = Stopwatch.StartNew();
        while (!condition() && timer.Elapsed < timeout) await Task.Delay(25);
        if (!condition()) throw new TimeoutException($"Timed out waiting for {operation}.");
    }

    static async Task RunTranslationChecksAsync()
    {
        var snapshot = new OcrSnapshot([new CapturedLine([
            new("A", new(10, 10, 30, 35)), new("weary", new(35, 10, 100, 35)),
            new("detective", new(105, 10, 220, 35)), new("waited.", new(225, 10, 310, 35))])], 500, 200, 0, 0, 0);
        var provider = new TestTranslationProvider();
        using var controller = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = provider };
        await controller.ActivateAsync(new(150, 20));
        Check(provider.Samples.Count == 0 && controller.State.Translation is null, "context translation sends no request before the learner clicks Translate context");
        var translating = controller.TranslateAsync();
        Check(controller.State.IsTranslationLoading && controller.State.Definition is not null && controller.State.Context?.Text == "A weary detective waited.", "translation loading preserves the validated definition and original source context");
        await provider.Started.Task;
        Check(provider.Samples.Single() == new LookupSample("detective", "A weary detective waited.", 8), "translation uses the captured target, exact occurrence and complete captured context");
        provider.Succeed("Một thám tử mệt mỏi đang chờ.", new(4, "thám tử")); await translating;
        Check(controller.State.Translation == "Một thám tử mệt mỏi đang chờ." && controller.State.Definition?.Word == "detective", "Vietnamese result appears alongside the unchanged English definition");
        Check(controller.State.TranslationHighlight == new TranslationHighlight(4, "thám tử"), "translation retains the Vietnamese equivalent for highlighting");
        await controller.RetryAsync();
        Check(controller.State.TranslationHighlight == new TranslationHighlight(4, "thám tử"), "definition Retry preserves a completed Vietnamese highlight");
        await controller.ActivateAsync(new(50, 20));
        Check(controller.State.Translation is null && controller.State.TranslationHighlight is null, "a new lookup clears the previous translation and its highlight");

        var retryProvider = new FailingTranslationProvider();
        using var retrying = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = retryProvider };
        await retrying.ActivateAsync(new(150, 20)); await retrying.TranslateAsync();
        Check(retrying.State.TranslationError == "Translation service is temporarily unavailable. Retry translation." && retrying.State.Definition is not null, "translation failure gives a useful independent Retry while retaining the English definition");
        await retrying.RetryTranslationAsync();
        Check(retrying.State.Translation == "Một thám tử đang chờ." && retrying.State.TranslationError is null, "translation Retry repeats translation without resetting or replacing the definition");

        var delayed = new DelayedTranslationProvider();
        using var closing = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = delayed };
        await closing.ActivateAsync(new(150, 20)); var late = closing.TranslateAsync(); await delayed.Started.Task;
        closing.Dismiss();
        Check(delayed.Cancellation.IsCancellationRequested, "closing the lookup cancels its in-flight translation request");
        delayed.Succeed("Late Vietnamese"); await late;
        Check(!closing.State.IsOpen && closing.State.Translation is null && closing.State.TranslationHighlight is null, "late translation completion cannot reopen a closed overlay");

        var replaceDelay = new DelayedTranslationProvider();
        using var replacing = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = replaceDelay };
        await replacing.ActivateAsync(new(150, 20)); var oldTranslation = replacing.TranslateAsync(); await replaceDelay.Started.Task;
        await replacing.ActivateAsync(new(50, 20));
        Check(replaceDelay.Cancellation.IsCancellationRequested && replacing.State.Context?.Word == "weary", "replacing a lookup cancels its previous translation");
        replaceDelay.Succeed("Late Vietnamese"); await oldTranslation;
        Check(replacing.State.Context?.Word == "weary" && replacing.State.Translation is null, "late translation from replaced lookup cannot alter the new overlay");

        var retryDelay = new DelayedTranslationProvider();
        using var definitionRetry = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = retryDelay };
        await definitionRetry.ActivateAsync(new(150, 20));
        var cancelledTranslation = definitionRetry.TranslateAsync(); await retryDelay.Started.Task;
        await definitionRetry.RetryAsync();
        Check(retryDelay.Cancellation.IsCancellationRequested && !definitionRetry.State.IsTranslationLoading,
            "definition Retry cancels pending translation and makes Translate context available again");
        retryDelay.Succeed("Obsolete Vietnamese"); await cancelledTranslation;
        Check(definitionRetry.State.Translation is null && !definitionRetry.State.IsTranslationLoading,
            "cancelled translation cannot publish after definition Retry");

        var selectionDelay = new DelayedTranslationProvider();
        using var selection = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = selectionDelay };
        await selection.ActivateAsync(new(450, 100)); await selection.SelectAsync(new(150, 20));
        Check(selection.State.Mode == LookupMode.Selection && selectionDelay.Cancellation == default,
            "selection definition does not automatically request context translation");
        var selectedTranslation = selection.TranslateAsync(); await selectionDelay.Started.Task;
        await selection.SelectAsync(new(50, 20));
        Check(selectionDelay.Cancellation.IsCancellationRequested && !selection.State.IsTranslationLoading && selection.State.Context?.Word == "weary",
            "changing selected word cancels translation while keeping selection mode available");
        selectionDelay.Succeed("Wrong word translation"); await selectedTranslation;
        Check(selection.State.Translation is null && selection.State.Context?.Word == "weary",
            "late translation cannot overwrite a newly selected word");
        selection.TranslationProvider = new FailingTranslationProvider();
        await selection.TranslateAsync(); await selection.RetryTranslationAsync();
        Check(selection.State.Translation == "Một thám tử đang chờ." && selection.State.Mode == LookupMode.Selection,
            "selection mode supports independent context translation Retry");

        using var both = new LookupController(new TranslationCapture(snapshot), new FailureProvider()) { TranslationProvider = new FailingTranslationProvider() };
        await both.ActivateAsync(new(150, 20)); await both.TranslateAsync();
        Check(both.State.Error is not null && both.State.TranslationError is not null,
            "definition and translation failures remain independently visible");
        await both.RetryTranslationAsync();
        Check(both.State.Error is not null && both.State.Translation is not null,
            "translation Retry does not clear an independent definition failure");
        await both.RetryAsync();
        Check(both.State.Error is null && both.State.Definition is not null && both.State.Translation is not null,
            "definition Retry preserves a completed translation");

        var fallback = new OcrSnapshot([new CapturedLine([
            new("Lanterns", new(10, 10, 70, 35)), new("glimmer", new(75, 10, 145, 35)), new("above", new(150, 10, 205, 35)), new("the", new(210, 10, 240, 35)), new("quiet", new(245, 10, 300, 35)), new("harbor", new(305, 10, 370, 35))])], 500, 200, 0, 0, 0);
        var fallbackContext = fallback.Context(fallback.Words[1]);
        Check(fallbackContext.Text == "Lanterns glimmer above the quiet harbor", "Context uses the captured phrase without requiring sentence punctuation");
        var fallbackProvider = new TestTranslationProvider();
        using var fallbackLookup = new LookupController(new TranslationCapture(fallback), new TranslationDefinitionProvider()) { TranslationProvider = fallbackProvider };
        await fallbackLookup.ActivateAsync(new(100, 20));
        var fallbackRequest = fallbackLookup.TranslateAsync(); await fallbackProvider.Started.Task;
        Check(fallbackProvider.Samples.Single() == (fallbackContext.Sample with { TargetStart = fallbackContext.TargetStart }), "translation uses the same complete phrase displayed in Context");
        fallbackProvider.Succeed("Những chiếc đèn lồng le lói trên bến cảng yên tĩnh."); await fallbackRequest;

        var paragraph = new OcrSnapshot([
            new([new("The", new(10, 10, 40, 35)), new("detective", new(45, 10, 155, 35)), new("waited.", new(160, 10, 250, 35))]),
            new([new("Rain", new(10, 40, 70, 65)), new("fell.", new(75, 40, 130, 65))]),
            new([new("Unrelated.", new(10, 140, 150, 165))])], 500, 200, 0, 0, 0);
        foreach (bool direct in new[] { true, false })
        {
            var paragraphTranslation = new TestTranslationProvider();
            var paragraphDefinition = new TestProvider();
            using var paragraphLookup = new LookupController(new TranslationCapture(paragraph), paragraphDefinition)
                { TranslationProvider = paragraphTranslation, TranslationLanguage = TranslationLanguages.Resolve("fr") };
            await paragraphLookup.ActivateAsync(direct ? new(80, 20) : new(450, 100), sourceApplication: new("FactoryGameSteam.exe", "Satisfactory"));
            if (!direct) await paragraphLookup.SelectAsync(new(80, 20));
            var paragraphRequest = paragraphLookup.TranslateAsync(); await paragraphTranslation.Started.Task;
            var expected = new LookupSample("detective", "The detective waited. Rain fell.") { SourceApplication = new("FactoryGameSteam.exe", "Satisfactory"), TranslationLanguage = "fr" };
            Check(paragraphLookup.State.Context?.Text == expected.Context &&
                paragraphDefinition.Samples.Single() == expected && paragraphTranslation.Samples.Single() == (expected with { TargetStart = 4 }),
                $"{(direct ? "direct" : "selection")} lookup displays the full activation group and passes the executable and window title separately to both requests");
            paragraphTranslation.Succeed("Le détective attendait. Il pleuvait."); await paragraphRequest;
        }
    }

    sealed class TestTranslationProvider : ITranslationProvider
    {
        internal List<LookupSample> Samples = [];
        internal TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<InferenceResult> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct)
        { Samples.Add(sample); Started.TrySetResult(); return await Result.Task.WaitAsync(ct); }
        internal void Succeed(string text, TranslationHighlight? highlight = null) => Result.TrySetResult(new(text, 10, 15, null, TranslationHighlight: highlight));
    }

    sealed class FailingTranslationProvider : ITranslationProvider
    {
        int calls;
        public Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct) =>
            ++calls == 1 ? Task.FromException<InferenceResult>(new ConnectionFailure("inference", "unavailable", "Translation service is temporarily unavailable. Retry translation.")) :
                Task.FromResult(new InferenceResult("Một thám tử đang chờ.", 10, 15, null));
    }

    sealed class DelayedTranslationProvider : ITranslationProvider
    {
        internal TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource<string> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CancellationToken Cancellation;
        public async Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct)
        { Cancellation = ct; Started.TrySetResult(); return new(await result.Task, 10, 15, null); }
        internal void Succeed(string text) => result.TrySetResult(text);
    }

    sealed class TranslationCapture(OcrSnapshot snapshot) : IMonitorCapture
    {
        public Task<OcrSnapshot> CaptureAsync(Point point, CancellationToken ct) => Task.FromResult(snapshot);
    }

    sealed class TranslationDefinitionProvider : IDefinitionProvider
    {
        public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct)
        {
            string definition = sample.Word == "lantern" ? "A portable light with a protective frame." : "A person who investigates crimes.";
            delta("{\"definition\":\"" + definition + "\"");
            return Task.FromResult(new InferenceResult("", 10, 15, null,
                Definition: new WordDefinition(sample.Word, sample.Word, "noun", definition, [], [], null, null)));
        }
    }
}
