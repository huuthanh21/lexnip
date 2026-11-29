using Lexnip.Connection;
using Lexnip.App.Platform;
using System.Diagnostics;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    internal static async Task<int> RunTranslationNativeCheckAsync()
    {
        var words = "A lantern swung above the narrow canal while rain traced silver lines across the old stone bridge and the late wind carried distant voices from the market as Mara kept one hand on the railing and watched its small flame bend whenever a cart crossed the square then steady itself again as if it had decided the dark was worth resisting.".Split(' ');
        words[^1] += ".";
        GetCursorPos(out var cursor);
        var monitor = MonitorBounds(cursor);
        int left = monitor.Left + 60, top = monitor.Top + 160;
        var lines = new List<CapturedLine>();
        for (int offset = 0, row = 0; offset < words.Length; offset += 9, row++)
        {
            var rowWords = words.Skip(offset).Take(9).Select((word, index) =>
                new CapturedWord(word, new Rect(left + index * 52, top + row * 34, left + index * 52 + 48, top + row * 34 + 28))).ToArray();
            lines.Add(new(rowWords));
        }
        var snapshot = new OcrSnapshot(lines.ToArray(), monitor.Width, monitor.Height, 0, 0, 0);
        var target = snapshot.Words.Single(w => w.Text == "lantern");
        cursor = new(target.Bounds.Left + 10, target.Bounds.Top + 10);
        using var connection = new ChatGptConnection();
        var initialStatus = await connection.StatusAsync();
        var saved = initialStatus.Accounts.SingleOrDefault(a => a.ClientId == initialStatus.ActiveClientId);
        if (saved is null || !saved.PlanEnabled || !saved.Renewable)
            throw new InvalidOperationException("Existing renewable plan connection unavailable for native translation smoke.");
        using var language = new LanguageProvider(connection);
        language.Configure(new("ChatGPT"));
        using var controller = new LookupController(new TranslationCapture(snapshot), new TranslationDefinitionProvider()) { TranslationProvider = language };
        using var overlay = new DefinitionOverlay(controller)
        { Monitor = monitor, Cursor = cursor, Scale = 1 };
        overlay.Start(installHooks: false);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, cursor.X, cursor.Y);
        overlay.InvokeOnThread(() =>
        {
            overlay.Scale = GetDpiForWindow(overlay.Hwnd) / 96.0;
            overlay.LayoutPanel();
        });
        await WaitUntilAsync(() => overlay.ViewState.Definition is not null, TimeSpan.FromSeconds(5), "direct overlay definition");
        if (overlay.ViewState.Mode != LookupMode.Direct || overlay.ViewState.Context?.Word != "lantern")
            throw new InvalidOperationException("Native translation smoke did not open a direct lookup.");
        await WaitUntilAsync(() => overlay.TranslationBounds.Left >= overlay.Panel.Left &&
            overlay.TranslationBounds.Right <= overlay.Panel.Right && overlay.TranslationBounds.Top > overlay.Panel.Top,
            TimeSpan.FromSeconds(5), "translation button layout");
        var expectedSource = string.Join(" ", words);
        if (overlay.ViewState.Context.Text != expectedSource)
            throw new InvalidOperationException("Long controlled source context was not preserved in the direct lookup.");
        if (!IsWindowVisible(overlay.Hwnd)) throw new InvalidOperationException("Direct definition overlay is not visible.");

        var translationTimer = Stopwatch.StartNew();
        var click = new Point(overlay.Monitor.Left + (overlay.TranslationBounds.Left + overlay.TranslationBounds.Right) / 2,
            overlay.Monitor.Top + (overlay.TranslationBounds.Top + overlay.TranslationBounds.Bottom) / 2);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, click.X, click.Y);
        if (!controller.State.IsTranslationLoading)
            throw new InvalidOperationException($"Native Translate context click at {click.X},{click.Y} did not start a request; calculated={overlay.Monitor.Left + (overlay.TranslationBounds.Left + overlay.TranslationBounds.Right) / 2},{overlay.Monitor.Top + (overlay.TranslationBounds.Top + overlay.TranslationBounds.Bottom) / 2}; monitor={overlay.Monitor.Left},{overlay.Monitor.Top}; button bounds={overlay.TranslationBounds.Left},{overlay.TranslationBounds.Top},{overlay.TranslationBounds.Right},{overlay.TranslationBounds.Bottom}; panel={overlay.Panel.Left},{overlay.Panel.Top},{overlay.Panel.Right},{overlay.Panel.Bottom}.");
        await WaitUntilAsync(() => !controller.State.IsTranslationLoading,
            TimeSpan.FromSeconds(100), "Vietnamese translation result or failure");
        if (controller.State.TranslationError is not null)
            throw new InvalidOperationException("Native translation inference failed: " + controller.State.TranslationError);
        if (controller.State.Translation is null) throw new InvalidOperationException("Native translation request ended without a result or useful error.");
        SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        await WaitUntilAsync(() => overlay.ViewState.Translation is not null, TimeSpan.FromSeconds(5), "translation rendered in overlay");
        if (overlay.ViewState.Definition?.Word != "lantern" || overlay.ViewState.Context?.Text != expectedSource || !IsWindowVisible(overlay.Hwnd))
            throw new InvalidOperationException("Translation replaced source/definition or hid the overlay.");

        var displayText = DefinitionOverlay.DefinitionText(overlay.ViewState.Definition!) + "\n\nSource\n" + overlay.ViewState.Context.Text;
        var measure = new Rect(0, 0, overlay.Panel.Width - 32, 0);
        var translationMeasure = new Rect(0, 0, overlay.TranslationBounds.Width - 32, 0);
        var dc = GetDC(overlay.Hwnd);
        var font = CreateFont(-(int)Math.Round(18 * overlay.Scale), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 4, 0, "Segoe UI");
        var previousFont = SelectObject(dc, font);
        int requiredHeight, translationRequiredHeight;
        try
        {
            DrawText(dc, displayText, displayText.Length, ref measure, 0x10 | 0x400);
            requiredHeight = measure.Height;
            var translatedText = "Vietnamese\n" + overlay.ViewState.Translation;
            DrawText(dc, translatedText, translatedText.Length, ref translationMeasure, 0x10 | 0x400);
            translationRequiredHeight = translationMeasure.Height;
        }
        finally { SelectObject(dc, previousFont); DeleteObject(font); ReleaseDC(overlay.Hwnd, dc); }
        int availableHeight = overlay.TranslationBounds.Top - overlay.Panel.Top - (int)(24 * overlay.Scale);
        int availableTranslationHeight = overlay.TranslationBounds.Height - (int)(12 * overlay.Scale);
        SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        if (requiredHeight > availableHeight && overlay.ContentOverflow == 0)
            throw new InvalidOperationException($"Long definition and source need {requiredHeight}px, but translation overlay leaves {availableHeight}px for them.");
        if (translationRequiredHeight > availableTranslationHeight && overlay.TranslationOverflow == 0)
            throw new InvalidOperationException($"Vietnamese translation needs {translationRequiredHeight}px, but its area provides {availableTranslationHeight}px.");
        if (overlay.TranslationBounds.Top <= overlay.Panel.Top || overlay.TranslationBounds.Bottom >= overlay.Panel.Bottom ||
            overlay.TranslationRetryBounds.Bottom >= overlay.Panel.Bottom)
            throw new InvalidOperationException("Translation controls are outside the visible panel.");
        var finalStatus = await connection.StatusAsync();
        if (initialStatus.HostId != finalStatus.HostId || initialStatus.ActiveClientId != finalStatus.ActiveClientId)
            throw new InvalidOperationException("Translation smoke changed the saved connection identity.");
        AppEvidence.Write("translation-native-smoke", $"PASS direct visible overlay; model=gpt-6.1-sol; effort=automatic; elapsedMs={translationTimer.Elapsed.TotalMilliseconds:F1}; sourceChars={expectedSource.Length}; measuredContentHeight={requiredHeight}; availableContentHeight={availableHeight}; translationHeight={translationRequiredHeight}; translationAvailable={availableTranslationHeight}; panelHeight={overlay.Panel.Height}; connectionPreserved=True");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "translation-native-smoke.txt"),
            $"PASS direct native overlay and actual Vietnamese translation. Model=gpt-6.1-sol with automatic reasoning; elapsed={translationTimer.Elapsed.TotalMilliseconds:F1}ms; source chars={expectedSource.Length}; definition/source DrawText height={requiredHeight}px (available {availableHeight}px); Vietnamese DrawText height={translationRequiredHeight}px (available {availableTranslationHeight}px); panel={overlay.Panel.Width}x{overlay.Panel.Height}px. The English definition and captured source remain visible in ViewState with the Vietnamese result; translation control bounds remain inside the open panel.\n");
        return 0;
    }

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
                { TranslationProvider = paragraphTranslation };
            await paragraphLookup.ActivateAsync(direct ? new(80, 20) : new(450, 100), sourceApplication: new("FactoryGameSteam.exe", "Satisfactory"));
            if (!direct) await paragraphLookup.SelectAsync(new(80, 20));
            var paragraphRequest = paragraphLookup.TranslateAsync(); await paragraphTranslation.Started.Task;
            var expected = new LookupSample("detective", "The detective waited. Rain fell.") { SourceApplication = new("FactoryGameSteam.exe", "Satisfactory") };
            Check(paragraphLookup.State.Context?.Text == expected.Context &&
                paragraphDefinition.Samples.Single() == expected && paragraphTranslation.Samples.Single() == (expected with { TargetStart = 4 }),
                $"{(direct ? "direct" : "selection")} lookup displays the full activation group and passes the executable and window title separately to both requests");
            paragraphTranslation.Succeed("Thám tử chờ đợi. Mưa rơi."); await paragraphRequest;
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
