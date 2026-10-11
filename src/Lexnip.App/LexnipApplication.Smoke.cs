using Lexnip.Connection;
using static Lexnip.OverlayPrototype.Native;
namespace Lexnip.App;
internal sealed partial class LexnipApplication
{
    async Task<double> ClickSmokeTranslationAsync(string source)
    {
        await WaitSmokeAsync(() => Overlay!.ViewState.Definition is not null && Overlay.ViewState.Generation == Controller!.State.Generation, "definition render");
        SendMessage(Overlay!.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        SendMessage(Overlay.Hwnd, 0x000F, 0, 0);
        var button = Overlay.TranslationBounds;
        var point = new Point(Overlay.Monitor.Left + (button.Left + button.Right) / 2, Overlay.Monitor.Top + (button.Top + button.Bottom) / 2);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        SendMessage(Overlay.Hwnd, DefinitionOverlay.ClickMessage, point.X, point.Y);
        if (!Controller!.State.IsTranslationLoading) throw new InvalidOperationException("Native Translate sentence click did not start translation.");
        await WaitSmokeAsync(() => !Controller.State.IsTranslationLoading, "clicked translation");
        if (Controller.State.TranslationError is not null) throw new InvalidOperationException(Controller.State.TranslationError);
        if (Controller.State.Translation is null || smokeTranslations!.Samples.Last().Sentence != source)
            throw new InvalidOperationException("Translation did not use the captured English sentence.");
        await WaitSmokeAsync(() => Overlay.ViewState.Translation is not null, "translation render");
        return timer.Elapsed.TotalMilliseconds;
    }
    static async Task WaitSmokeAsync(Func<bool> condition, string operation)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && timer.Elapsed < TimeSpan.FromSeconds(100)) await Task.Delay(25);
        if (!condition()) throw new TimeoutException("Timed out waiting for " + operation);
    }
    sealed class SmokeDefinitions(IDefinitionProvider provider) : IDefinitionProvider
    {
        internal readonly List<LookupSample> Samples = [];
        public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct)
        { Samples.Add(sample); return provider.DefineAsync(sample, delta, ct); }
    }
    sealed class SmokeTranslations(ITranslationProvider provider) : ITranslationProvider
    {
        internal readonly List<LookupSample> Samples = [];
        public Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct)
        { Samples.Add(sample); return provider.TranslateAsync(sample, ct); }
    }
}
