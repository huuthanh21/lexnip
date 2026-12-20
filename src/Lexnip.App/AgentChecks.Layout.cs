using Lexnip.Connection;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
internal static partial class AgentChecks
{
    static async Task RunLayoutChecksAsync()
    {
        var snapshot = new OcrSnapshot([new CapturedLine([new("detective", new(20, 20, 180, 50))])], 1920, 1080, 0, 0, 0);
        var capture = new MutableCapture(snapshot);
        using var controller = new LookupController(capture, new FailureProvider()) { TranslationProvider = new FailingTranslationProvider() };
        using var overlay = new DefinitionOverlay(controller);
        overlay.Start(installHooks: false);
        await controller.ActivateAsync(new(40, 30)); await controller.TranslateAsync();
        SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        // Fixture inputs and layout belong to the overlay thread.
        overlay.InvokeOnThread(() =>
        {
            overlay.Monitor = new(0, 0, 1920, 1080);
            overlay.LayoutPanel(new Rect(16, 16, 576, 996));
            Check(overlay.RetryBounds.Width > 0 && overlay.TranslationRetryBounds.Width > 0 && overlay.ContextBounds.Height > 0,
                "layout completes Retry and Context targets before painting");
            var layout = overlay.Layout;
            SendMessage(overlay.Hwnd, 0x000F, 0, 0);
            SendMessage(overlay.Hwnd, 0x000F, 0, 0);
            Check(ReferenceEquals(layout, overlay.Layout), "painting reuses the completed layout without changing geometry");
        });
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
        RunRenderingChecks(overlay);
        overlay.InvokeOnThread(() =>
        {
            var completed = overlay.ViewState;
            foreach (double scale in new[] { 1d, 2d })
            {
                overlay.Scale = scale;
                overlay.ViewState = completed with { Translation = null, TranslationError = null, IsTranslationLoading = false };
                overlay.LayoutPanel();
                Check(overlay.TranslationBounds.Height == (int)(36 * scale) &&
                    overlay.TranslationBounds.Width < overlay.Panel.Width / 2 &&
                    overlay.TranslationBounds.Left == overlay.Panel.Left + (int)(24 * scale) &&
                    overlay.TranslationBounds.Top - overlay.Layout.Content!.Viewport.Bottom == (int)(12 * scale),
                    $"translation action stays compact and left aligned with reduced top spacing at {scale * 100} percent scaling");
                overlay.ViewState = completed;
                overlay.LayoutPanel();
                Check(overlay.ContentOverflow == 0 && overlay.TranslationOverflow == 0 &&
                    Math.Abs(overlay.Layout.Translated!.Viewport.Top - overlay.Layout.Content!.Runs[^1].Card.Bottom - (int)(12 * scale)) <= 1,
                    $"translation follows Context with a 12-DIP gap and no clipping at {scale * 100} percent scaling (gap={overlay.Layout.Translated!.Viewport.Top - overlay.Layout.Content!.Runs[^1].Card.Bottom}, definitionOverflow={overlay.ContentOverflow}, translationOverflow={overlay.TranslationOverflow})");
                var aligned = completed with { Translation = "Một con mèo đang nhảy.", TranslationHighlight = new(4, "con mèo") };
                overlay.ViewState = aligned;
                overlay.LayoutPanel();
                Check(overlay.Layout.Translated!.Runs[^1].Run.Highlight == aligned.TranslationHighlight,
                    $"translation layout carries the Vietnamese phrase highlight at {scale * 100} percent scaling");
                foreach (var pending in new[] { aligned with { IsTranslationLoading = true }, aligned with { TranslationError = "Retry translation." } })
                {
                    overlay.ViewState = pending; overlay.LayoutPanel();
                    Check(overlay.Layout.Translated!.Runs[^1].Run.Highlight is null,
                        "translation loading and error text never inherit a completed translation highlight");
                }
            }
            overlay.Scale = 1;
            overlay.ViewState = completed with { IsLoading = true, Definition = null, Meaning = "Partial streamed definition" };
            overlay.LayoutPanel();
            InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
            var loadingPanel = overlay.Panel;
            Check(overlay.IsDefinitionLoading && overlay.VietnameseMeaningBounds.Width == 0 && overlay.UsageBounds.Width == 0 && overlay.ContextBounds.Width == 0 &&
                overlay.TranslationBounds.Width == 0 && overlay.ContentOverflow == 0 && overlay.TranslationOverflow == 0,
                "the streamed English definition has no Vietnamese meaning, Context, translation or scroll targets before completion");
            overlay.ViewState = overlay.ViewState with { Meaning = new string('x', 4000) };
            overlay.LayoutPanel();
            Check(overlay.Panel.Height == loadingPanel.Height,
                "partial streamed definition text does not change the skeleton layout");
            overlay.ViewState = completed;
            overlay.LayoutPanel();
        });
        overlay.InvokeOnThread(() =>
        {
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            // Retire the oversized rendering fixture before comparing real popper heights.
            overlay.LayoutPanel();
            InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
        });
        Check(!overlay.ContextExpanded && overlay.ContextBounds.Height > 0, "source context starts hidden behind the Context expander");
        int collapsedHeight = overlay.Panel.Height;
        overlay.InvokeOnThread(() =>
        {
            var completed = overlay.ViewState;
            bool HasMeaning(string text) => overlay.Layout.Content!.Runs.Any(item => item.Run.Value == text);
            void ToggleMeaning()
            {
                var row = overlay.VietnameseMeaningBounds;
                SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + row.Left + 20, overlay.Monitor.Top + row.Top + 12);
            }
            var initial = overlay.VietnameseMeaningBounds;
            Check(!overlay.VietnameseMeaningExpanded && initial.Height > 0 && initial.Bottom < overlay.ContextBounds.Top && !HasMeaning("thám tử"),
                "completed lookup places the collapsed Vietnamese meaning above Context");
            ToggleMeaning();
            Check(overlay.VietnameseMeaningExpanded && HasMeaning("thám tử") && !overlay.ContextExpanded &&
                overlay.Panel.Height > collapsedHeight && ReferenceEquals(controller.State, completed),
                "native click reveals the Vietnamese word translation without changing lookup or context translation state");
            overlay.ViewState = completed with { Definition = completed.Definition! with { VietnameseMeaning = null } };
            overlay.LayoutPanel();
            Check(HasMeaning("Vietnamese meaning unavailable") && HasMeaning(completed.Definition!.Definition),
                "unavailable Vietnamese meaning preserves the displayed English definition");
            overlay.ViewState = completed;
            overlay.LayoutPanel();
            ToggleMeaning();
            Check(!overlay.VietnameseMeaningExpanded && !HasMeaning("thám tử") && overlay.Panel.Height == collapsedHeight,
                "closing Vietnamese meaning restores the compact definition");

            const string note = "Detective usually refers to crime work. Investigator is broader and can apply to insurance or research.";
            const string example = "Detectives interviewed a witness whose sister was a detective.";
            Check(overlay.UsageBounds.Width == 0, "definitions without usage content have no usage row");
            overlay.ViewState = completed with { Definition = completed.Definition! with { Word = "detectives", UsageNote = note, Examples = [example] } };
            overlay.LayoutPanel();
            DefinitionOverlay.PositionedRun[] UsageBody() => overlay.Layout.Content!.Runs.Where(item =>
                item.Run.Section == DefinitionOverlay.DefinitionSection.Usage && item.Run.SectionBody).ToArray();
            void ToggleUsage()
            {
                var row = overlay.UsageBounds;
                SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + row.Left + 20, overlay.Monitor.Top + row.Top + 12);
            }
            Check(!overlay.UsageExpanded && overlay.UsageBounds.Top > overlay.VietnameseMeaningBounds.Bottom &&
                overlay.UsageBounds.Bottom < overlay.ContextBounds.Top && UsageBody().Length == 0,
                "usage and examples start collapsed between Vietnamese meaning and Context");
            ToggleUsage();
            var body = UsageBody();
            Check(overlay.UsageExpanded && !overlay.ContextExpanded && !overlay.VietnameseMeaningExpanded &&
                ReferenceEquals(controller.State, completed), "native click reveals usage and examples without changing the lookup");
            Check(body.Select(item => item.Run.Value).SequenceEqual(["When to use it", note, "Example sentences", example]) &&
                body[0].Run.Weight > body[1].Run.Weight && body[2].Run.Weight > body[3].Run.Weight &&
                body[2].Bounds.Top - body[1].Bounds.Bottom > body[3].Bounds.Top - body[2].Bounds.Bottom &&
                overlay.Layout.Content!.Runs.Single(item => item.Run.Section == DefinitionOverlay.DefinitionSection.Usage && item.Run.IsExpander)
                    .Card.Bottom > body[3].Bounds.Bottom,
                "usage and examples have separate headings and spacing inside one expandable row");
            Check(body[3].Run.BoldRanges?.Select(range => body[3].Run.Value.Substring((int)range.StartPosition, (int)range.Length))
                .SequenceEqual(["Detectives", "detective"]) == true && body[1].Run.BoldRanges is null,
                "only the whole headword and lookup form are bold in example sentences");
            Check(!body[2].Run.Bullet && body[3].Run.Bullet && body[3].Bounds.Left > body[2].Bounds.Left &&
                body[3].Bounds.Right == body[2].Bounds.Right, "example sentences reserve a bullet gutter for wrapped lines");
            ToggleUsage();
            Check(!overlay.UsageExpanded && UsageBody().Length == 0, "closing the usage row hides the note and examples");
            overlay.ViewState = completed;
            overlay.LayoutPanel();
        });
        var context = overlay.ContextBounds;
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + context.Left + 20, overlay.Monitor.Top + context.Top + 12);
        await Task.Delay(220); // Allow the user-triggered Context reveal to finish.
        overlay.InvokeOnThread(() => { InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); });
        Check(overlay.ContextExpanded && overlay.Panel.Height > collapsedHeight && controller.State.Translation is not null,
            "Context expands the source context without changing the definition or translation");
        context = overlay.ContextBounds;
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + context.Left + 20, overlay.Monitor.Top + context.Top + 12);
        overlay.InvokeOnThread(() => { InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); });
        Check(!overlay.ContextExpanded && overlay.Panel.Height == collapsedHeight, "Context collapses back to the compact definition");

        overlay.InvokeOnThread(() =>
        {
            overlay.Scale = 2;
            overlay.ContextExpanded = true;
            overlay.ViewState = controller.State with { Context = controller.State.Context! with { Text = string.Join(" ", Enumerable.Repeat("An unusually long captured sentence remains available.", 80)) }, Translation = string.Join(" ", Enumerable.Repeat("Một câu tiếng Việt dài vẫn có thể đọc được.", 80)) };
            overlay.LayoutPanel(new Rect(16, 16, 1136, 1064));
            Check(overlay.ContentOverflow > 0 && overlay.TranslationOverflow > 0 &&
                overlay.Layout.Content!.Offset == 0 && overlay.Layout.Translated!.Offset == 0,
                "layout completes scroll limits and offsets before painting");
            SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        });
        Check(overlay.ContentOverflow > 0 && overlay.TranslationOverflow > 0,
            "long English source and Vietnamese result expose overflow at 200 percent display scaling");
        var foreground = GetForegroundWindow();
        // Wheel messages contain screen coordinates, including monitors with negative origins.
        var wheelPoint = new Point(overlay.Panel.Left + 80, overlay.Panel.Top + 240);
        SendMessage(overlay.Hwnd, 0x020A, (nint)(-120L << 16), (nint)((wheelPoint.Y << 16) | (wheelPoint.X & 0xffff)));
        wheelPoint = new(overlay.TranslationBounds.Left + 80, overlay.TranslationBounds.Top + 40);
        SendMessage(overlay.Hwnd, 0x020A, (nint)(-120L << 16), (nint)((wheelPoint.Y << 16) | (wheelPoint.X & 0xffff)));
        Check(overlay.ContentOffset > 0 && overlay.TranslationOffset > 0 && GetForegroundWindow() == foreground,
            "mouse wheel scrolls the hovered definition or translation region without taking focus");
        overlay.InvokeOnThread(() =>
        {
            var contextBeforeScroll = overlay.ContextBounds;
            var wheel = new Point(overlay.Monitor.Left + overlay.Panel.Left + 80, overlay.Monitor.Top + overlay.Panel.Top + 240);
            SendMessage(overlay.Hwnd, 0x020A, (nint)(-120L << 16), (nint)((wheel.Y << 16) | (wheel.X & 0xffff)));
            Check(overlay.Layout.Content!.Offset == overlay.ContentOffset && !overlay.ContextBounds.Equals(contextBeforeScroll),
                "scrolling updates the clipped Context target before painting");
            overlay.ContentOffset = overlay.TranslationOffset = int.MaxValue;
            overlay.LayoutPanel(overlay.Panel);
            Check(overlay.ContentOffset == overlay.ContentOverflow && overlay.TranslationOffset == overlay.TranslationOverflow,
                "layout clamps both requested scroll offsets before painting");
            overlay.ContentOffset = overlay.TranslationOffset = 0;
            overlay.LayoutPanel(overlay.Panel);
        });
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
        Check(DefinitionOverlay.DefinitionText(new WordDefinition("detective", "detective", "noun", "A person investigating crimes.", [], [], null, "B2")).Contains("B2") &&
            !DefinitionOverlay.DefinitionText(new WordDefinition("detective", "detective", "noun", "A person investigating crimes.", [], [], null, "B2")).Contains("Estimated", StringComparison.OrdinalIgnoreCase),
            "definition overlay shows CEFR level alone without an Estimated label");
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, 1, 1);
        Check(!controller.State.IsOpen, "native outside click dismisses a direct definition and its translation");
        await controller.ActivateAsync(new(40, 30));
        SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + overlay.Panel.Right - 34, overlay.Monitor.Top + overlay.Panel.Top + 30);
        Check(controller.State.IsOpen, "clicking the former close button area leaves the definition open");
        overlay.InvokeOnThread(() =>
        {
            var row = overlay.VietnameseMeaningBounds;
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + row.Left + 20, overlay.Monitor.Top + row.Top + 12);
        });
        await controller.ActivateAsync(new(900, 700));
        overlay.InvokeOnThread(() => { SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0); InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); });
        Check(overlay.ViewState.Mode == LookupMode.Selection && overlay.ViewState.Context is null && overlay.Panel.Width == 0,
            "selection shows grouped text containers until a lookup target is selected");
        Check(overlay.ContextBounds.Width == 0 && overlay.TranslationBounds.Width == 0 && overlay.RetryBounds.Width == 0 &&
            overlay.TranslationRetryBounds.Width == 0 && overlay.ContentUpBounds.Width == 0 && overlay.ContentDownBounds.Width == 0 &&
            overlay.TranslationUpBounds.Width == 0 && overlay.TranslationDownBounds.Width == 0 &&
            overlay.ContentOffset == 0 && overlay.TranslationOffset == 0,
            "selection without a panel clears every previous layout target and scroll offset");
        RunRenderingChecks(overlay, selection: true);
        RunSelectionVisualChecks(overlay);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + 40, overlay.Monitor.Top + 30);
        await WaitUntilAsync(() => controller.State.Context is not null, TimeSpan.FromSeconds(5), "selection without popper");
        overlay.InvokeOnThread(() => { SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0); InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); });
        Check(overlay.Panel.Width > 0 && !overlay.ContextExpanded && !overlay.VietnameseMeaningExpanded,
            "selecting a grouped word opens its definition with both disclosures collapsed");

        capture.Snapshot = new OcrSnapshot([
            new([new("detective", new(300, 50, 460, 80))]),
            new([new("detective", new(600, 200, 760, 230))]),
            new([new("nearby", new(620, 260, 720, 290))]),
            new([new("42", new(1300, 200, 1360, 230))])], 1920, 1080, 0, 0, 0);
        await controller.ActivateAsync(new(900, 700));
        overlay.InvokeOnThread(() =>
        {
            overlay.Monitor = new(0, 0, 1920, 1080); overlay.Scale = 1;
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
        });
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, 650, 210);
        await WaitUntilAsync(() => controller.State.Definition is not null, TimeSpan.FromSeconds(5), "selection placement");
        overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
        Check(overlay.Panel.Top == 238 && overlay.Panel.Left == 600,
            $"selection definition opens beneath the selected word even with nearby text (panel={overlay.Panel.Left},{overlay.Panel.Top})");
        var selectedPanel = overlay.Panel;
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, 1320, 210);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, 1400, 400);
        Check(overlay.Panel.Equals(selectedPanel) && controller.State.Context?.Word == "detective",
            "non-target and blank clicks keep the definition anchored to the selected occurrence");

        foreach (var origin in new[] { new Point(0, 0), new Point(-1920, -1080) })
        {
            capture.Snapshot = new OcrSnapshot([
                new([new("detective", new(origin.X + 600, origin.Y + 200, origin.X + 760, origin.Y + 230))]),
                new([new("detective", new(origin.X + 1800, origin.Y + 1000, origin.X + 1900, origin.Y + 1030))])], 1920, 1080, 0, 0, 0);
            await controller.ActivateAsync(new(origin.X + 900, origin.Y + 700));
            overlay.InvokeOnThread(() =>
            {
                overlay.Monitor = new(origin.X, origin.Y, origin.X + 1920, origin.Y + 1080); overlay.Scale = 2;
                SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            });
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, origin.X + 650, origin.Y + 210);
            await WaitUntilAsync(() => controller.State.Definition is not null, TimeSpan.FromSeconds(5), "scaled selection placement");
            overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
            Check(overlay.Panel.Left == 600 && overlay.Panel.Top == 246,
                $"selection placement uses word bounds and a scaled gap at monitor origin {origin.X},{origin.Y}");

            long selectedGeneration = controller.State.Generation;
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, origin.X + 1850, origin.Y + 1010);
            await WaitUntilAsync(() => controller.State.Generation > selectedGeneration && controller.State.Definition is not null,
                TimeSpan.FromSeconds(5), "edge selection placement");
            overlay.InvokeOnThread(() => SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0));
            Check(overlay.Panel.Right == 1904 && overlay.Panel.Bottom == 984 && overlay.Panel.Top >= 16,
                $"selecting another occurrence near the bottom right keeps the definition above its word and on screen at origin {origin.X},{origin.Y}");
        }
        await RunSelectedWordVisualChecksAsync(overlay, controller, capture);
    }
}
