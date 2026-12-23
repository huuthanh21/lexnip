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
            Check(overlay.RetryBounds.Width > 0 && overlay.TranslationRetryBounds.Width > 0 && overlay.ContextTabBounds.Height > 0,
                "layout completes Retry and tab targets before painting");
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
            var withHeader = completed with
            {
                Definition = completed.Definition! with { CefrLevel = "B2", Ipa = "dɪˈtek.tɪv", UsageLabels = ["formal"] }
            };
            overlay.Scale = 1;
            overlay.ViewState = withHeader;
            overlay.LayoutPanel();
            var headerItems = overlay.Layout.Header!.Items;
            Check(headerItems.Length == 4 && headerItems[0].Text == "B2" && headerItems[0].Kind == 2 &&
                headerItems[1].Text == "/dɪˈtek.tɪv/" && headerItems[1].Kind == 0 &&
                headerItems[0].Bounds.Right <= headerItems[1].Bounds.Left &&
                headerItems[0].Bounds.Top == headerItems[1].Bounds.Top &&
                headerItems[2].Kind == 3 && headerItems[3].Kind == 1,
                "header places the CEFR badge on the left of IPA followed by italic part of speech and usage labels");

            foreach (double scale in new[] { 1d, 2d })
            {
                overlay.Scale = scale;
                overlay.ActiveTab = DefinitionOverlay.DefinitionTab.Meaning;
                overlay.ViewState = completed with { Translation = null, TranslationError = null, IsTranslationLoading = false };
                overlay.LayoutPanel();
                Check(overlay.Layout.Footer.Height == (int)(42 * scale) &&
                    overlay.TranslationBounds.Width < overlay.Panel.Width / 2 &&
                    overlay.TranslationBounds.Left >= overlay.Panel.Left &&
                    overlay.TranslationBounds.Top >= overlay.Layout.Footer.Top &&
                    overlay.TranslationBounds.Bottom <= overlay.Layout.Footer.Bottom,
                    $"Meaning tab footer keeps the Translate context action compact and left aligned at {scale * 100} percent scaling");

                overlay.ActiveTab = DefinitionOverlay.DefinitionTab.Context;
                overlay.LayoutPanel();
                Check(overlay.ContentOverflow == 0 && overlay.TranslationBounds.Width > 0 &&
                    overlay.Layout.Content!.Runs.Any(r => r.Run.Kind == DefinitionOverlay.RunKind.ContextQuote) &&
                    overlay.Layout.Content!.Runs.Any(r => r.Run.Kind == DefinitionOverlay.RunKind.TranslateAction),
                    $"idle Context tab pairs the captured sentence with an inline Translate action at {scale * 100} percent scaling");

                var aligned = completed with { Translation = "Một con mèo đang nhảy.", TranslationHighlight = new(4, "con mèo") };
                overlay.ViewState = aligned;
                overlay.LayoutPanel();
                var card = overlay.Layout.Content!.Runs.Single(r => r.Run.Kind == DefinitionOverlay.RunKind.TranslationCard);
                Check(overlay.ContentOverflow == 0 && card.Run.Highlight == aligned.TranslationHighlight &&
                    overlay.TranslationBounds.Width == 0,
                    $"Context tab renders the completed Vietnamese translation card with phrase highlight at {scale * 100} percent scaling");
                foreach (var pending in new[] { aligned with { IsTranslationLoading = true }, aligned with { TranslationError = "Retry translation." } })
                {
                    overlay.ViewState = pending; overlay.LayoutPanel();
                    var pendingCard = overlay.Layout.Content!.Runs.Single(r => r.Run.Kind == DefinitionOverlay.RunKind.TranslationCard);
                    Check(pendingCard.Run.Highlight is null,
                        "translation loading and error text never inherit a completed translation highlight");
                }
            }
            overlay.Scale = 1;
            overlay.ActiveTab = DefinitionOverlay.DefinitionTab.Meaning;
            overlay.ViewState = completed with { IsLoading = true, Definition = null, Meaning = "Partial streamed definition" };
            overlay.LayoutPanel();
            InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
            var loadingPanel = overlay.Panel;
            Check(overlay.IsDefinitionLoading && overlay.MeaningTabBounds.Width == 0 && overlay.UsageTabBounds.Width == 0 &&
                overlay.ContextTabBounds.Width == 0 && overlay.WordTranslationBounds.Width == 0 &&
                overlay.TranslationBounds.Width == 0 && overlay.ContentOverflow == 0,
                "the streamed English definition has no tabs, Vietnamese peek, translation, or scroll targets before completion");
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
            overlay.ActiveTab = DefinitionOverlay.DefinitionTab.Meaning;
            // Retire the oversized rendering fixture before comparing real popper heights.
            overlay.LayoutPanel();
            InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
        });
        Check(overlay.ActiveTab == DefinitionOverlay.DefinitionTab.Meaning && overlay.ContextTabBounds.Height > 0,
            "completed lookup opens on the Meaning tab with Context available in the tab bar");
        int collapsedHeight = overlay.Panel.Height;
        overlay.InvokeOnThread(() =>
        {
            var completed = overlay.ViewState;
            bool HasRun(string text) => overlay.Layout.Content!.Runs.Any(item => item.Run.Value == text);
            void ClickRect(Rect target) => SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage,
                overlay.Monitor.Left + (target.Left + target.Right) / 2, overlay.Monitor.Top + (target.Top + target.Bottom) / 2);

            var initial = overlay.WordTranslationBounds;
            Check(!overlay.WordTranslationExpanded && initial.Height > 0 && !HasRun("thám tử"),
                "completed lookup starts with the inline Vietnamese peek hidden");
            ClickRect(initial);
            Check(overlay.WordTranslationExpanded && HasRun("thám tử") &&
                overlay.ActiveTab == DefinitionOverlay.DefinitionTab.Meaning && ReferenceEquals(controller.State, completed),
                "native click reveals the Vietnamese word translation inline without leaving the Meaning tab or changing lookup state");
            overlay.ViewState = completed with { Definition = completed.Definition! with { WordTranslation = null } };
            overlay.LayoutPanel();
            Check(HasRun("Vietnamese meaning unavailable") && HasRun(completed.Definition!.Definition),
                "unavailable Vietnamese meaning preserves the displayed English definition");
            overlay.ViewState = completed;
            overlay.LayoutPanel();
            ClickRect(overlay.WordTranslationBounds);
            Check(!overlay.WordTranslationExpanded && !HasRun("thám tử") && overlay.Panel.Height == collapsedHeight,
                "hiding Vietnamese meaning restores the compact Meaning tab");

            overlay.ViewState = completed with { TranslationLanguage = Lexnip.Connection.TranslationLanguages.Resolve("ja") };
            overlay.LayoutPanel();
            Check(HasRun("Reveal Japanese meaning"), "the reveal label names the lookup translation language");
            overlay.ViewState = completed;

            const string note = "Detective usually refers to crime work. Investigator is broader and can apply to insurance or research.";
            const string example = "Detectives interviewed a witness whose sister was a detective.";
            Check(overlay.UsageTabBounds.Width == 0, "definitions without usage content omit the Usage tab");
            overlay.ViewState = completed with { Definition = completed.Definition! with { Word = "detectives", UsageNote = note, Examples = [example] } };
            overlay.LayoutPanel();
            Check(overlay.UsageTabBounds.Width > 0 && overlay.UsageTabBounds.Left > overlay.MeaningTabBounds.Right &&
                overlay.UsageTabBounds.Right < overlay.ContextTabBounds.Left,
                "Usage & examples tab appears between Meaning and Context when usage content is present");
            ClickRect(overlay.UsageTabBounds);
            var usageRuns = overlay.Layout.Content!.Runs;
            Check(overlay.ActiveTab == DefinitionOverlay.DefinitionTab.Usage && ReferenceEquals(controller.State, completed),
                "native click switches to the Usage & examples tab without changing the lookup");
            Check(usageRuns.Select(item => item.Run.Value).SequenceEqual([note, "In sentences", example]) &&
                usageRuns[0].Run.Kind == DefinitionOverlay.RunKind.UsageNote &&
                usageRuns[1].Run.Weight > usageRuns[2].Run.Weight &&
                usageRuns[1].Bounds.Top - usageRuns[0].Bounds.Bottom > usageRuns[2].Bounds.Top - usageRuns[1].Bounds.Bottom,
                "Usage tab separates the accented usage note from the example sentences");
            Check(usageRuns[2].Run.BoldRanges?.Select(range => usageRuns[2].Run.Value.Substring((int)range.StartPosition, (int)range.Length))
                .SequenceEqual(["Detectives", "detective"]) == true && usageRuns[0].Run.BoldRanges is null,
                "only the whole headword and lookup form are bold in example sentences");
            Check(!usageRuns[1].Run.Bullet && usageRuns[2].Run.Bullet && usageRuns[2].Bounds.Left > usageRuns[1].Bounds.Left &&
                usageRuns[2].Bounds.Right == usageRuns[1].Bounds.Right,
                "example sentences reserve a bullet gutter for wrapped lines");

            ClickRect(overlay.MeaningTabBounds);
            Check(overlay.ActiveTab == DefinitionOverlay.DefinitionTab.Meaning, "clicking Meaning switches back to the Meaning tab");
            ClickRect(overlay.TranslationBounds);
            Check(overlay.ActiveTab == DefinitionOverlay.DefinitionTab.Context &&
                overlay.Layout.Content!.Runs.Any(r => r.Run.Kind == DefinitionOverlay.RunKind.ContextQuote) &&
                overlay.Layout.Content!.Runs.Any(r => r.Run.Kind == DefinitionOverlay.RunKind.TranslationCard),
                "clicking the Meaning footer action switches to the Context tab with source and translation paired");

            ClickRect(overlay.MeaningTabBounds);
            overlay.ViewState = completed;
            overlay.LayoutPanel();
        });

        overlay.InvokeOnThread(() =>
        {
            overlay.Scale = 2;
            overlay.ActiveTab = DefinitionOverlay.DefinitionTab.Context;
            overlay.ViewState = controller.State with
            {
                Context = controller.State.Context! with { Text = string.Join(" ", Enumerable.Repeat("An unusually long captured sentence remains available.", 80)) },
                Translation = string.Join(" ", Enumerable.Repeat("Một câu tiếng Việt dài vẫn có thể đọc được.", 80))
            };
            overlay.LayoutPanel(new Rect(16, 16, 1136, 1064));
            Check(overlay.ContentOverflow > 0 && overlay.Layout.Content!.Offset == 0,
                "layout completes unified scroll limits and offsets before painting");
            SendMessage(overlay.Hwnd, 0x000F, 0, 0);
        });
        Check(overlay.ContentOverflow > 0,
            "long English context and Vietnamese translation expose unified scroll overflow at 200 percent display scaling");
        var foreground = GetForegroundWindow();
        var wheelPoint = new Point(overlay.Panel.Left + 80, overlay.Panel.Top + 260);
        SendMessage(overlay.Hwnd, 0x020A, (nint)(-120L << 16), (nint)((wheelPoint.Y << 16) | (wheelPoint.X & 0xffff)));
        Check(overlay.ContentOffset > 0 && GetForegroundWindow() == foreground,
            "mouse wheel scrolls the active tab without taking focus");
        overlay.InvokeOnThread(() =>
        {
            var topBeforeScroll = overlay.Layout.Content!.Runs[0].Bounds.Top;
            var wheel = new Point(overlay.Monitor.Left + overlay.Panel.Left + 80, overlay.Monitor.Top + overlay.Panel.Top + 260);
            SendMessage(overlay.Hwnd, 0x020A, (nint)(-120L << 16), (nint)((wheel.Y << 16) | (wheel.X & 0xffff)));
            Check(overlay.Layout.Content!.Offset == overlay.ContentOffset && overlay.Layout.Content!.Runs[0].Bounds.Top < topBeforeScroll,
                "scrolling updates positioned content runs before painting");
            overlay.ContentOffset = int.MaxValue;
            overlay.LayoutPanel(overlay.Panel);
            Check(overlay.ContentOffset == overlay.ContentOverflow,
                "layout clamps requested scroll offset before painting");
            overlay.ContentOffset = 0;
            overlay.LayoutPanel(overlay.Panel);
        });
        retry = new((overlay.ContentDownBounds.Left + overlay.ContentDownBounds.Right) / 2, (overlay.ContentDownBounds.Top + overlay.ContentDownBounds.Bottom) / 2);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, retry.X, retry.Y);
        Check(overlay.ContentOffset > 0 && GetForegroundWindow() == foreground,
            "native scroll buttons reveal overflow without changing lookup or taking focus");
        for (int i = 0; i < 500 && overlay.ContentOffset < overlay.ContentOverflow; i++)
        {
            var down = overlay.ContentDownBounds;
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, (down.Left + down.Right) / 2, (down.Top + down.Bottom) / 2);
        }
        Check(overlay.ContentOffset == overlay.ContentOverflow,
            "native scrolling reaches the final lines of long context and translation text");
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
            var row = overlay.WordTranslationBounds;
            SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + row.Left + 20, overlay.Monitor.Top + row.Top + 12);
        });
        await controller.ActivateAsync(new(900, 700));
        overlay.InvokeOnThread(() => { SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0); InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); });
        Check(overlay.ViewState.Mode == LookupMode.Selection && overlay.ViewState.Context is null && overlay.Panel.Width == 0,
            "selection shows grouped text containers until a lookup target is selected");
        Check(overlay.MeaningTabBounds.Width == 0 && overlay.ContextTabBounds.Width == 0 && overlay.TranslationBounds.Width == 0 &&
            overlay.RetryBounds.Width == 0 && overlay.TranslationRetryBounds.Width == 0 &&
            overlay.ContentUpBounds.Width == 0 && overlay.ContentDownBounds.Width == 0 && overlay.ContentOffset == 0,
            "selection without a panel clears every previous layout target and scroll offset");
        RunRenderingChecks(overlay, selection: true);
        RunSelectionVisualChecks(overlay);
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, overlay.Monitor.Left + 40, overlay.Monitor.Top + 30);
        await WaitUntilAsync(() => controller.State.Context is not null, TimeSpan.FromSeconds(5), "selection without popper");
        overlay.InvokeOnThread(() => { SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0); InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); });
        Check(overlay.Panel.Width > 0 && overlay.ActiveTab == DefinitionOverlay.DefinitionTab.Meaning && !overlay.WordTranslationExpanded,
            "selecting a grouped word opens its definition on the Meaning tab with Vietnamese peek hidden");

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
        capture.Snapshot = new OcrSnapshot([new([new("Take", new(10, 10, 65, 32)), new("5", new(70, 10, 85, 32)),
            new("minutes,", new(90, 10, 180, 32)), new("please!", new(185, 10, 250, 32))])], 1920, 1080, 0, 0, 0);
        await controller.ActivateAsync(new(900, 700));
        overlay.InvokeOnThread(() =>
        {
            overlay.Monitor = new(0, 0, 1920, 1080); overlay.Scale = 1;
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            SendMessage(overlay.Hwnd, DefinitionOverlay.PressMessage, 230, 15);
            SendMessage(overlay.Hwnd, 0x0200, 0, (15 << 16) | 30);
            Check(controller.State.Context is null, "drag preview does not start a lookup");
            SendMessage(overlay.Hwnd, DefinitionOverlay.ReleaseMessage, 320, 15);
        });
        await WaitUntilAsync(() => controller.State.Definition is not null, TimeSpan.FromSeconds(5), "phrase release");
        Check(controller.State.Context?.Word == "Take 5 minutes, please" && controller.State.Sample.IsPhrase,
            "release in whitespace commits the last highlighted range with internal punctuation and numbers");
        overlay.InvokeOnThread(() =>
        {
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            var committed = overlay.ViewState;
            var panel = overlay.Panel;
            SendMessage(overlay.Hwnd, DefinitionOverlay.PressMessage, 20, 15);
            SendMessage(overlay.Hwnd, 0x0200, 0, (15 << 16) | 120);
            Check(overlay.CancelSelection(), "a drag can be cancelled with a prior definition open");
            SendMessage(overlay.Hwnd, DefinitionOverlay.ReleaseMessage, panel.Left + 25, panel.Bottom - 20);
            Check(ReferenceEquals(controller.State, committed) && overlay.Panel.Equals(panel),
                "release over the restored panel after cancellation cannot trigger a new request");
            overlay.ViewState = committed with { Definition = committed.Definition! with {
                Headword = "don't count your chickens before they hatch" } };
            overlay.LayoutPanel();
            var header = overlay.Layout.Header!;
            Check(header.Title.Height > 30 && header.Items.All(item => item.Bounds.Top >= header.Title.Bottom) &&
                overlay.MeaningTabBounds.Top >= header.Title.Bottom, "a long heading wraps above metadata and tabs");
            overlay.ViewState = committed;
            overlay.LayoutPanel();
        });
        await RunSelectedWordVisualChecksAsync(overlay, controller, capture);
    }
}
