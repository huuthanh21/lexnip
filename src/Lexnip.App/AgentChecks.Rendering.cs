using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal static partial class AgentChecks
{
    static void RunRenderingChecks(DefinitionOverlay overlay, bool selection = false)
    {
        bool retainedFrame = true;
        int samples = 0;
        uint sampledColor = 0, expectedColor = 0;
        overlay.InvokeOnThread(() =>
        {
            overlay.Monitor = MonitorBounds(new(0, 0));
            overlay.LayoutPanel(overlay.Panel);
            SetWindowPos(overlay.Hwnd, -1, overlay.Monitor.Left, overlay.Monitor.Top, overlay.Monitor.Width, overlay.Monitor.Height, 0x0010);
            ShowWindow(overlay.Hwnd, 8);
            InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
            var word = overlay.ViewState.Snapshot!.Words.First();
            var sample = selection ? new Point(word.Bounds.Left - overlay.Monitor.Left + 4, word.Bounds.Bottom - overlay.Monitor.Top + 4) :
                new Point(overlay.Panel.Left + 12, overlay.Panel.Top + 16);
            var dc = GetDC(overlay.Hwnd);
            uint expected;
            try { expected = GetPixel(dc, sample.X, sample.Y); }
            finally { ReleaseDC(overlay.Hwnd, dc); }
            overlay.BackgroundPainted = presented =>
            {
                samples++;
                expectedColor = expected; sampledColor = GetPixel(presented, sample.X, sample.Y);
                retainedFrame &= GetPixel(presented, sample.X, sample.Y) == expected && expected != 0x00FF00FF && expected != 0xFFFFFFFF;
            };
            for (int i = 0; i < 30; i++)
            {
                var point = selection ? new Point(sample.X + i, sample.Y) : i % 2 == 0 ?
                    new Point(overlay.ContextTabBounds.Left + 8, overlay.ContextTabBounds.Top + 8) : new Point(overlay.Panel.Left + 20, overlay.Panel.Top + 20);
                SendMessage(overlay.Hwnd, 0x0200, 0, (nint)((point.Y << 16) | (point.X & 0xffff)));
                // Streaming and theme changes can repaint containers without a hover effect.
                if (selection) InvalidateRect(overlay.Hwnd, 0, false);
                UpdateWindow(overlay.Hwnd);
            }
            overlay.BackgroundPainted = null;
        });
        Check(samples == 30 && retainedFrame, (selection ? "selection container repaints retain the presented frame without transparent flashes" :
            "hover repaints retain the presented overlay instead of exposing its transparent clear frame") +
            $" (paints={samples}, expected={expectedColor:X8}, sampled={sampledColor:X8})");
    }
    static void RunSelectionVisualChecks(DefinitionOverlay overlay)
    {
        overlay.InvokeOnThread(() =>
        {
            var previous = overlay.ViewState;
            var previousCursor = GetCursor();
            var monitor = overlay.Monitor;
            var image = Enumerable.Repeat((byte)255, checked(monitor.Width * monitor.Height * 4)).ToArray();
            // A black glyph pixel proves that the original screenshot survives the container.
            int glyph = (30 * monitor.Width + 50) * 4;
            image[glyph] = image[glyph + 1] = image[glyph + 2] = 0;
            var snapshot = new OcrSnapshot([new([new("word", new(monitor.Left + 40, monitor.Top + 20, monitor.Left + 100, monitor.Top + 50)),
                new("42", new(monitor.Left + 110, monitor.Top + 20, monitor.Left + 140, monitor.Top + 50))])], monitor.Width, monitor.Height, 0, 0, 0)
                { Desktop = new(image, monitor.Width, monitor.Height) };
            void Move(int x, int y)
            {
                SendMessage(overlay.Hwnd, 0x0200, 0, (nint)((y << 16) | (x & 0xffff)));
                UpdateWindow(overlay.Hwnd);
            }
            uint Pixel(int x, int y)
            {
                var dc = GetDC(overlay.Hwnd);
                try { return GetPixel(dc, x, y); } finally { ReleaseDC(overlay.Hwnd, dc); }
            }
            try
            {
                overlay.ViewState = previous with { Snapshot = snapshot }; overlay.LayoutPanel(default(Rect));
                Move(300, 300); InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
                Check(Pixel(300, 300) == 0x006B6B6B && Pixel(60, 30) == 0x00F9F9F9 && Pixel(50, 30) == 0x000A0A0A,
                    "selection dims captured background and preserves original glyph pixels inside a text container");
                int paints = 0; overlay.BackgroundPainted = _ => paints++;
                Move(60, 30); uint highlighted = Pixel(60, 30);
                Check(highlighted != 0x00F9F9F9 && Pixel(120, 30) == 0x00F9F9F9 && Pixel(300, 300) == 0x006B6B6B && paints == 1,
                    "hover highlights only the eligible word without changing its neighbors or dimmed background");
                Move(65, 32);
                Check(paints == 1, "moving within the same word avoids redundant selection paints");
                Move(38, 18);
                Check(Pixel(60, 30) == highlighted && paints == 1 && GetCursor() == LoadCursor(0, 32649),
                    "the added selection margin retains the word highlight and uses the hand pointer cursor");
                Move(120, 30);
                Check(Pixel(60, 30) == 0x00F9F9F9 && Pixel(120, 30) == 0x00F9F9F9 && GetCursor() == LoadCursor(0, 32512),
                    "hovering a non-target removes the previous word highlight and restores the arrow cursor");
                Move(60, 30); Move(300, 300);
                Check(Pixel(60, 30) == 0x00F9F9F9, "leaving text clears the hover highlight");
                overlay.LayoutPanel(new Rect(35, 15, 150, 60)); Move(60, 30);
                Check(Pixel(60, 30) != highlighted, "definition panel prevents highlighting captured words beneath its controls");
            }
            finally
            {
                overlay.BackgroundPainted = null; overlay.ViewState = previous; overlay.LayoutPanel(default(Rect));
                SetCursor(previousCursor);
                InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
            }
        });
        RunContextHighlightChecks(overlay);
    }
    static void RunContextHighlightChecks(DefinitionOverlay overlay)
    {
        overlay.InvokeOnThread(() =>
        {
            var screen = GetDC(overlay.Hwnd); var dc = CreateCompatibleDC(screen);
            var info = new BitmapInfo { Size = 40, Width = 160, Height = -100, Planes = 1, BitCount = 32 };
            var bitmap = CreateDIBSection(screen, ref info, 0, out var bits, 0, 0); var old = SelectObject(dc, bitmap);
            using var renderer = new OverlayTextRenderer();
            byte[] Render(string text, int start, int width = 160, string word = "word")
            {
                DefinitionOverlay.Fill(dc, new(0, 0, 160, 100), 0x00FFFFFF);
                renderer.Draw(dc, new(0, 0, width, 100), text, 14, 400, 0, 0, highlightStart: start, highlightWord: start < 0 ? null : word);
                GdiFlush(); var pixels = new byte[160 * 100 * 4];
                System.Runtime.InteropServices.Marshal.Copy(bits, pixels, 0, pixels.Length); return pixels;
            }
            try
            {
                var plain = Render("word word.", -1); var highlighted = Render("word word.", 5);
                var changed = Enumerable.Range(0, 160 * 100).Where(i =>
                    !plain.AsSpan(i * 4, 3).SequenceEqual(highlighted.AsSpan(i * 4, 3))).ToArray();
                Check(changed.Length > 0 && changed.All(i => i % 160 > 30 && i % 160 < 75),
                    "Context paints yellow behind only the selected repeated word while preserving neighboring text");
                plain = Render("prefix detective.", -1, 60);
                highlighted = Render("prefix detective.", 7, 60, "detective");
                changed = Enumerable.Range(0, 160 * 100).Where(i =>
                    !plain.AsSpan(i * 4, 3).SequenceEqual(highlighted.AsSpan(i * 4, 3))).ToArray();
                Check(changed.Length > 0 && changed.All(i => i % 160 < 60) && changed.Max(i => i / 160) > 30,
                    "Context highlight follows wrapped glyph ranges and stays inside the text viewport");
                plain = Render("mèo mèo.", -1);
                highlighted = Render("mèo mèo.", 4, word: "mèo");
                changed = Enumerable.Range(0, 160 * 100).Where(i =>
                    !plain.AsSpan(i * 4, 3).SequenceEqual(highlighted.AsSpan(i * 4, 3))).ToArray();
                Check(changed.Length > 0 && changed.All(i => i % 160 >= renderer.Width("mèo", 14, 400)),
                    "Vietnamese highlighting preserves accents and selects only the aligned repeated occurrence");
                plain = Render("Một cuộc gặp gỡ tình cờ.", -1, 60);
                highlighted = Render("Một cuộc gặp gỡ tình cờ.", 4, 60, "cuộc gặp gỡ tình cờ");
                changed = Enumerable.Range(0, 160 * 100).Where(i =>
                    !plain.AsSpan(i * 4, 3).SequenceEqual(highlighted.AsSpan(i * 4, 3))).ToArray();
                Check(changed.Length > 0 && changed.All(i => i % 160 < 60) && changed.Max(i => i / 160) > 30,
                    "Vietnamese phrase highlighting wraps across lines and clips to the text viewport");
            }
            finally { SelectObject(dc, old); DeleteObject(bitmap); DeleteDC(dc); ReleaseDC(overlay.Hwnd, screen); }
        });
    }

    static async Task RunSelectedWordVisualChecksAsync(DefinitionOverlay overlay, LookupController controller, MutableCapture capture)
    {
        var monitor = MonitorBounds(new(0, 0));
        var image = Enumerable.Repeat((byte)255, checked(monitor.Width * monitor.Height * 4)).ToArray();
        int glyph = (30 * monitor.Width + 170) * 4;
        image[glyph] = image[glyph + 1] = image[glyph + 2] = 0;
        capture.Snapshot = new OcrSnapshot([new([
            new("word", new(monitor.Left + 40, monitor.Top + 20, monitor.Left + 100, monitor.Top + 50)),
            new("word", new(monitor.Left + 160, monitor.Top + 20, monitor.Left + 220, monitor.Top + 50))])],
            monitor.Width, monitor.Height, 0, 0, 0) { Desktop = new(image, monitor.Width, monitor.Height) };
        void Move(int x, int y) => SendMessage(overlay.Hwnd, 0x0200, 0, (nint)((y << 16) | (x & 0xffff)));
        void Paint() { InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd); }
        uint Pixel(int x, int y)
        {
            var dc = GetDC(overlay.Hwnd);
            try { return GetPixel(dc, x, y); } finally { ReleaseDC(overlay.Hwnd, dc); }
        }
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, monitor.Left + 180, monitor.Top + 30);
        await WaitUntilAsync(() => controller.State.Definition is not null, TimeSpan.FromSeconds(5), "direct selected highlight");
        overlay.InvokeOnThread(() =>
        {
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            Move(300, 300); Paint();
            Check(Pixel(180, 30) == 0x00C0F2FC && Pixel(60, 30) != 0x00C0F2FC && Pixel(170, 30) == 0x00083A44,
                "direct lookup persistently highlights only the chosen repeated word and preserves captured glyph pixels");
            var completed = overlay.ViewState;
            overlay.ViewState = completed with { IsLoading = true, Definition = null }; overlay.LayoutPanel(overlay.Panel); Paint();
            Check(Pixel(180, 30) == 0x00C0F2FC, "direct selected highlight is visible while the definition loads");
            overlay.ViewState = completed with { Definition = null, Error = "Retry" }; overlay.LayoutPanel(overlay.Panel); Paint();
            Check(Pixel(180, 30) == 0x00C0F2FC, "direct selected highlight remains visible on definition failure");
            overlay.ViewState = completed;
            overlay.LayoutPanel(overlay.Panel);
        });
        SendMessage(overlay.Hwnd, DefinitionOverlay.ActivateMessage, monitor.Left + 300, monitor.Top + 300);
        await WaitUntilAsync(() => controller.State.Mode == LookupMode.Selection, TimeSpan.FromSeconds(5), "selection highlight refresh");
        overlay.InvokeOnThread(() =>
        {
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0); Paint();
            Check(Pixel(180, 30) == 0x00F9F9F9, "fresh selection activation clears the previous selected highlight");
        });
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, monitor.Left + 38, monitor.Top + 18);
        await WaitUntilAsync(() => controller.State.Definition is not null, TimeSpan.FromSeconds(5), "selected highlight from word margin");
        overlay.InvokeOnThread(() =>
        {
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            Move(300, 300); Paint();
            uint selected = Pixel(60, 30);
            Check(selected == 0x00BCEEF7 && Pixel(180, 30) == 0x00F9F9F9,
                "selection retains the chosen word highlight after a margin click and moving away");
            Move(60, 30); Paint();
            Check(Pixel(60, 30) == selected, "hovering the selected word does not apply its tint twice");
            Move(180, 30); Paint();
            Check(Pixel(60, 30) == selected && Pixel(180, 30) == selected,
                "hovering another word keeps the selected word highlighted alongside hover feedback");
            Move(overlay.Panel.Left + 20, overlay.Panel.Top + 20); Paint();
            Check(Pixel(60, 30) == selected && Pixel(180, 30) == 0x00F9F9F9,
                "moving into the definition retains the selected highlight and clears the other word's hover");
        });
        SendMessage(overlay.Hwnd, DefinitionOverlay.ClickMessage, monitor.Left + 180, monitor.Top + 30);
        await WaitUntilAsync(() => controller.State.Context?.TargetStart == 5, TimeSpan.FromSeconds(5), "replace repeated highlighted word");
        overlay.InvokeOnThread(() =>
        {
            SendMessage(overlay.Hwnd, DefinitionOverlay.StateMessage, 0, 0);
            Move(300, 300); Paint();
            Check(Pixel(60, 30) == 0x00F9F9F9 && Pixel(180, 30) == 0x00BCEEF7,
                "selecting another occurrence transfers the persistent highlight to its exact captured bounds");
        });
    }
}
