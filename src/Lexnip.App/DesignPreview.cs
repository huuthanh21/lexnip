using Lexnip.Connection;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

// Deterministic UI samples: no desktop capture, browser consent or inference.
internal sealed class PreviewCapture : IMonitorCapture
{
    public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct) => Task.FromResult(new OcrSnapshot(
        [new CapturedLine([
            new("A moment of", new(cursor.X - 160, cursor.Y - 10, cursor.X - 30, cursor.Y + 24)),
            new("serendipity", new(cursor.X - 20, cursor.Y - 10, cursor.X + 120, cursor.Y + 24)),
            new("led her to a book she didn’t know she needed.", new(cursor.X + 130, cursor.Y - 10, cursor.X + 650, cursor.Y + 24))])],
        1920, 1080, 0, 0, 0));
}
internal sealed class PreviewDefinition : IDefinitionProvider
{
    public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct) => Task.FromResult(new InferenceResult("", 0, 0, null,
        Definition: new WordDefinition("serendipity", "serendipity", "noun", "The chance discovery of something pleasant or valuable when you were looking for something else.", [], ["good fortune", "happy accident"], "ˌser.ənˈdɪp.ə.ti", "C1", "sự tình cờ gặp điều tốt đẹp")));
}
internal sealed class PreviewTranslation : ITranslationProvider
{
    public Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct) => Task.FromResult(new InferenceResult("Một cuộc gặp gỡ tình cờ đã đưa cô đến cuốn sách mà cô không biết mình cần.", 0, 0, null, TranslationHighlight: new(4, "cuộc gặp gỡ tình cờ")));
}
