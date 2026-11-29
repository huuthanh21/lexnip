using Lexnip.Connection;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static int count;
    static readonly List<string> assertions = [];
    static void Check(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); count++; assertions.Add("PASS " + message); }
    internal static async Task<int> RunAsync()
    {
        RunOcrChecks();
        await RunCompoundOcrChecksAsync();
        await RunTranslationChecksAsync();
        var line = new CapturedLine([
            new("A", new(10, 10, 30, 35)), new("weary", new(35, 10, 100, 35)),
            new("detective", new(105, 10, 220, 35)), new("waited.", new(225, 10, 310, 35))]);
        var distant = new CapturedLine([new("Unrelated.", new(10, 700, 200, 730))]);
        var snapshot = new OcrSnapshot([line, distant], 1920, 1080, 15, 200, 215);
        var capture = new TestCapture(snapshot);
        var provider = new TestProvider();
        using var controller = new LookupController(capture, provider);
        var activation = controller.ActivateAsync(new(150, 20));
        Check(controller.State.IsOpen && controller.State.IsLoading, "activation presents loading immediately");
        await activation;
        Check(capture.Count == 1, "one monitor capture/OCR per activation");
        Check(controller.State.Mode == LookupMode.Direct && controller.State.Context?.Word == "detective" &&
            ReferenceEquals(controller.State.SelectedTarget, snapshot.LookupTargets[2]), "cursor-over-word routes directly and retains the captured target");
        Check(provider.Samples.Single() == new LookupSample("detective", "A weary detective waited."), "request contains selected word and complete captured context only");
        Check(controller.State.Definition?.PartOfSpeech == "noun" && controller.State.Context?.Text == "A weary detective waited.", "validated fields and captured context reach overlay");
        var inflectedProvider = new TestProvider("wait");
        using (var inflected = new LookupController(new TestCapture(snapshot), inflectedProvider))
        {
            await inflected.ActivateAsync(new(260, 20));
            var target = inflected.State.SelectedTarget;
            Check(inflected.State.Context?.Word == "waited" && inflected.State.Definition?.Word == "waited" &&
                DefinitionOverlay.DefinitionTitle(inflected.State) == "wait" &&
                DefinitionOverlay.DefinitionText(inflected.State.Definition!).StartsWith("wait\n") &&
                ReferenceEquals(target, snapshot.LookupTargets[3]) && inflectedProvider.Samples.Single().Word == "waited",
                "direct definition displays the headword while request, context and source highlight retain the inflected target");
            Check(DefinitionOverlay.DefinitionTitle(inflected.State with { Definition = null }) == "waited",
                "provisional definition title retains the selected word until the headword is validated");
            await inflected.ActivateAsync(new(900, 500));
            await inflected.SelectAsync(new(260, 20));
            Check(DefinitionOverlay.DefinitionTitle(inflected.State) == "wait" &&
                inflected.State.Context?.Text == "A weary detective waited." &&
                ReferenceEquals(inflected.State.SelectedTarget, target),
                "selection definition uses the headword without changing captured text or the selected occurrence");
        }
        await controller.ActivateAsync(new(900, 500));
        Check(controller.State.Mode == LookupMode.Selection && controller.State.Context is null && controller.State.SelectedTarget is null && provider.Samples.Count == 1,
            "away-from-text activation retains snapshot and clears the selected target without sending monitor text to provider");
        var delayed = new DelayedProvider();
        using var cancellable = new LookupController(new TestCapture(snapshot), delayed);
        var old = cancellable.ActivateAsync(new(150, 20));
        await delayed.Started.Task;
        delayed.Publish("{\"definition\":\"Provisional meaning\",\"word\":\"detective\",\"partOfSpeech\":\"noun\"");
        Check(cancellable.State.Meaning == "Provisional meaning" && cancellable.State.Definition is null && cancellable.State.IsLoading &&
            ReferenceEquals(cancellable.State.SelectedTarget, snapshot.LookupTargets[2]), "meaning streams first while the captured target persists and remaining fields wait for validation");
        cancellable.Dismiss();
        Check(delayed.Cancellation.IsCancellationRequested, "dismiss cancels the provider request");
        delayed.Finish("detective"); await old;
        Check(!cancellable.State.IsOpen && cancellable.State.Definition is null, "late uncancellable result cannot reopen a dismissed overlay");
        var first = new DelayedProvider();
        var switchProvider = new SwitchProvider(first);
        using var replacing = new LookupController(new TestCapture(snapshot), switchProvider);
        var previous = replacing.ActivateAsync(new(150, 20)); await first.Started.Task;
        await replacing.ActivateAsync(new(65, 20));
        first.Finish("detective"); await previous;
        Check(replacing.State.Context?.Word == "weary" && replacing.State.Definition?.Word == "weary" && replacing.State.Meaning != "Late result", "replaced request ignores both late stream chunks and completion");
        var failureProvider = new FailureProvider();
        var failureCapture = new TestCapture(snapshot);
        using var failing = new LookupController(failureCapture, failureProvider);
        await failing.ActivateAsync(new(150, 20));
        Check(failing.State.IsOpen && failing.State.Error == "Provider usage limit reached. Retry later." && !failing.State.IsLoading, "provider failure remains open with useful Retry guidance");
        await failing.RetryAsync();
        Check(failing.State.Definition is not null && failing.State.Error is null && failureCapture.Count == 1 &&
            ReferenceEquals(failing.State.SelectedTarget, snapshot.LookupTargets[2]), "Retry repeats the same context and captured target without recapturing or local quota");
        var route = new AppInputRouter { Bounds = new(0, 0, 1920, 1080) };
        var p = new Point(100, 100);
        Check(!route.Mouse(0x20B, 2, false, false, false, false, p).Consume && !route.Mouse(0x20C, 2, false, false, false, false, p).Consume, "ordinary Forward press/release pass through");
        Check(route.Mouse(0x20B, 2, true, false, false, false, p).Activate, "default shortcut consumes and activates");
        route.Shortcut = new(1);
        Check(route.Mouse(0x20C, 2, false, false, false, false, p) is { Consume: true, Click: false }, "activation release stays consumed after rebinding without UI click");
        route.Mouse(0x204, 0, false, false, false, false, p);
        Check(!route.Mouse(0x205, 0, false, false, false, false, p).Click, "right click cannot trigger definition UI action");
        route.Mouse(0x201, 0, false, false, false, false, p);
        Check(route.Escape(true, false) && route.Mouse(0x202, 0, false, false, false, false, p).Consume && route.Escape(false, true), "Esc closes while matched mouse/keyboard releases stay consumed");
        var slowCapture = new SlowCapture(); var unused = new TestProvider();
        using var closedCapture = new LookupController(slowCapture, unused);
        var recognizing = closedCapture.ActivateAsync(p); closedCapture.Dismiss();
        slowCapture.Result.SetResult(snapshot); await recognizing;
        Check(!closedCapture.State.IsOpen && unused.Samples.Count == 0, "late capture after dismissal cannot start inference or reopen UI");
        await RunSettingsChecksAsync();
        await RunSelectionChecksAsync();
        await RunGamepadChecksAsync();
        await RunLayoutChecksAsync();
        var quitCapture = new TestCapture(snapshot);
        using var quitController = new LookupController(quitCapture, new TestProvider());
        quitController.Dispose();
        await quitController.ActivateAsync(new(150, 20));
        await quitController.RetryAsync();
        await quitController.SelectAsync(new(150, 20));
        await quitController.TranslateAsync();
        await quitController.RetryTranslationAsync();
        Check(!quitController.State.IsOpen && quitCapture.Count == 0,
            "Quit permanently prevents queued activation or Retry from starting new work");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "agent-checks.txt"), $"PASS {count} lookup/input assertions\n" + string.Join("\n", assertions) + "\n");
        return 0;
    }
    sealed class SlowCapture : IMonitorCapture
    {
        internal TaskCompletionSource<OcrSnapshot> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<OcrSnapshot> CaptureAsync(Point point, CancellationToken ct) => Result.Task;
    }
    sealed class SwitchProvider(DelayedProvider first) : IDefinitionProvider
    {
        readonly TestProvider next = new(); int calls;
        public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct) =>
            ++calls == 1 ? first.DefineAsync(sample, delta, ct) : next.DefineAsync(sample, delta, ct);
    }
    sealed class FailureProvider : IDefinitionProvider
    {
        int calls; readonly TestProvider next = new();
        public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct) =>
            ++calls == 1 ? Task.FromException<InferenceResult>(new ConnectionFailure("usage", "rate_limit", "Provider usage limit reached. Retry later.")) : next.DefineAsync(sample, delta, ct);
    }
    sealed class DelayedProvider : IDefinitionProvider
    {
        internal TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource<InferenceResult> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Action<string>? delta;
        internal CancellationToken Cancellation;
        public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> callback, CancellationToken ct)
        { delta = callback; Cancellation = ct; Started.TrySetResult(); return result.Task; }
        internal void Publish(string chunk) => delta!(chunk);
        internal void Finish(string word)
        { delta!("{\"definition\":\"Late result\""); result.SetResult(new("", 20, 30, null, Definition: new(word, word, "noun", "Late result", [], [], null, null))); }
    }
    sealed class TestCapture(OcrSnapshot snapshot) : IMonitorCapture
    {
        internal int Count;
        public async Task<OcrSnapshot> CaptureAsync(Point point, CancellationToken ct)
        { Count++; await Task.Yield(); return snapshot; }
    }
    sealed class TestProvider(string? headword = null) : IDefinitionProvider
    {
        internal List<LookupSample> Samples = [];
        public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct)
        {
            Samples.Add(sample); delta("{\"definition\":\"A person who investigates crimes.\"");
            return Task.FromResult(new InferenceResult("", 10, 15, null, Definition: new WordDefinition(sample.Word, headword ?? sample.Word, "noun", "A person who investigates crimes.", [], ["investigator"], null, "B2", "thám tử")));
        }
    }
}


