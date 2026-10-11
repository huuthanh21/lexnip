using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal static partial class AgentChecks
{
    static void RunRenderingChecks(DefinitionOverlay overlay, bool selection = false)
    {
        bool retainedFrame = true;
        int samples = 0;
        overlay.InvokeOnThread(() =>
        {
            overlay.Monitor = MonitorBounds(new(0, 0));
            SetWindowPos(overlay.Hwnd, -1, overlay.Monitor.Left, overlay.Monitor.Top, overlay.Monitor.Width, overlay.Monitor.Height, 0x0010);
            ShowWindow(overlay.Hwnd, 8);
            InvalidateRect(overlay.Hwnd, 0, false); UpdateWindow(overlay.Hwnd);
            var word = overlay.ViewState.Snapshot!.Words.First();
            var sample = selection ? new Point(word.Bounds.Left - overlay.Monitor.Left + 4, word.Bounds.Bottom - overlay.Monitor.Top) :
                new Point(overlay.Panel.Left + 12, overlay.Panel.Top + 16);
            var dc = GetDC(overlay.Hwnd);
            uint expected;
            try { expected = GetPixel(dc, sample.X, sample.Y); }
            finally { ReleaseDC(overlay.Hwnd, dc); }
            overlay.BackgroundPainted = presented =>
            {
                samples++;
                retainedFrame &= GetPixel(presented, sample.X, sample.Y) == expected && expected != 0x00FF00FF && expected != 0xFFFFFFFF;
            };
            for (int i = 0; i < 30; i++)
            {
                var point = selection ? new Point(sample.X + i, sample.Y) : i % 2 == 0 ?
                    new Point(overlay.CloseBounds.Left + 8, overlay.CloseBounds.Top + 8) : new Point(overlay.Panel.Left + 20, overlay.Panel.Top + 20);
                SendMessage(overlay.Hwnd, 0x0200, 0, (nint)((point.Y << 16) | (point.X & 0xffff)));
                // Streaming and theme changes can repaint underlines even without a hover effect.
                if (selection) InvalidateRect(overlay.Hwnd, 0, false);
                UpdateWindow(overlay.Hwnd);
            }
            overlay.BackgroundPainted = null;
        });
        Check(samples == 30 && retainedFrame, selection ? "selection underline repaints retain the presented frame without transparent flashes" :
            "hover repaints retain the presented overlay instead of exposing its transparent clear frame");
    }
}
