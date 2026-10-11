using Lexnip.Connection;
using Lexnip.OverlayPrototype;
using static Lexnip.OverlayPrototype.Native;
namespace Lexnip.App;
internal static partial class AgentChecks
{
    static async Task RunLayoutChecksAsync()
    {
        var snapshot = new OcrSnapshot([new CapturedLine([new("detective", new(20, 20, 180, 50))])], 1920, 1080, 0, 0, 0);
        using var controller = new LookupController(new TranslationCapture(snapshot), new FailureProvider()) { TranslationProvider = new FailingTranslationProvider() };
        using var overlay = new DefinitionOverlay(controller);
        overlay.Start(installHooks: false);
        await controller.ActivateAsync(new(40, 30)); await controller.TranslateAsync();
        SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        overlay.Monitor = new(0, 0, 1920, 1080); overlay.Panel = new(16, 16, 576, 996);
        overlay.RetryBounds = new(32, 938, 156, 980);
        // Paint through the native HWND, so tests observe the actual interactive rectangles.
        SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        Check(overlay.RetryBounds.Right <= overlay.TranslationRetryBounds.Left,
            "simultaneous definition and translation failures have independent native Retry targets");
        var retry = new Point((overlay.RetryBounds.Left + overlay.RetryBounds.Right) / 2, (overlay.RetryBounds.Top + overlay.RetryBounds.Bottom) / 2);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, retry.X, retry.Y);
        await WaitUntilAsync(() => controller.State.Definition is not null, TimeSpan.FromSeconds(5), "native definition Retry");
        Check(controller.State.Error is null && controller.State.TranslationError is not null,
            "clicking definition Retry leaves translation failure available for its own Retry");
        SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        retry = new((overlay.TranslationRetryBounds.Left + overlay.TranslationRetryBounds.Right) / 2, (overlay.TranslationRetryBounds.Top + overlay.TranslationRetryBounds.Bottom) / 2);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, retry.X, retry.Y);
        await WaitUntilAsync(() => controller.State.Translation is not null, TimeSpan.FromSeconds(5), "native translation Retry");
        Check(controller.State.Definition is not null && controller.State.TranslationError is null,
            "clicking translation Retry preserves the completed definition");

        overlay.Scale = 2; overlay.Panel = new(16, 16, 1136, 1064); overlay.RetryBounds = new(32, 948, 296, 1048);
        overlay.ViewState = controller.State with { Context = controller.State.Context! with { Sentence = string.Join(" ", Enumerable.Repeat("An unusually long captured sentence remains available.", 80)) }, Translation = string.Join(" ", Enumerable.Repeat("Một câu tiếng Việt dài vẫn có thể đọc được.", 80)) };
        SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        Check(overlay.ContentOverflow > 0 && overlay.TranslationOverflow > 0,
            "long English source and Vietnamese result expose overflow at 200 percent display scaling");
        var foreground = GetForegroundWindow();
        retry = new((overlay.ContentDownBounds.Left + overlay.ContentDownBounds.Right) / 2, (overlay.ContentDownBounds.Top + overlay.ContentDownBounds.Bottom) / 2);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, retry.X, retry.Y);
        retry = new((overlay.TranslationDownBounds.Left + overlay.TranslationDownBounds.Right) / 2, (overlay.TranslationDownBounds.Top + overlay.TranslationDownBounds.Bottom) / 2);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, retry.X, retry.Y);
        Check(overlay.ContentOffset > 0 && overlay.TranslationOffset > 0 && GetForegroundWindow() == foreground,
            "native scroll buttons reveal English and Vietnamese overflow without changing lookup or taking focus");
        for (int i = 0; i < 500 && (overlay.ContentOffset < overlay.ContentOverflow || overlay.TranslationOffset < overlay.TranslationOverflow); i++)
        {
            var down = overlay.ContentDownBounds;
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, (down.Left + down.Right) / 2, (down.Top + down.Bottom) / 2);
            down = overlay.TranslationDownBounds;
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, (down.Left + down.Right) / 2, (down.Top + down.Bottom) / 2);
        }
        Check(overlay.ContentOffset == overlay.ContentOverflow && overlay.TranslationOffset == overlay.TranslationOverflow,
            "native scrolling reaches the final lines of long source and Vietnamese text");
        Check(DefinitionOverlay.DefinitionText(new WordDefinition("detective", "noun", "A person investigating crimes.", [], [], null, "B2")).Contains("B2") &&
            !DefinitionOverlay.DefinitionText(new WordDefinition("detective", "noun", "A person investigating crimes.", [], [], null, "B2")).Contains("Estimated", StringComparison.OrdinalIgnoreCase),
            "definition overlay shows CEFR level alone without an Estimated label");
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, 1, 1);
        Check(!controller.State.IsOpen, "native outside click dismisses a direct definition and its translation");
    }
}
