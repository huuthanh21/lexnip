using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    bool loadingAnimation;
    internal bool IsDefinitionLoading => ViewState.IsLoading && ViewState.Context is not null;

    void UpdateLoadingAnimation(nint hwnd, bool visible)
    {
        bool animate = visible && IsDefinitionLoading && !palette.HighContrastMode &&
            SystemParametersInfo(0x1042, 0, out bool animations, 0) && animations;
        if (animate == loadingAnimation) return;
        loadingAnimation = animate;
        if (animate) loadingAnimation = SetTimer(hwnd, LoadingTimer, 33, 0) != 0;
        else KillTimer(hwnd, LoadingTimer);
    }

    void PaintDefinitionSkeleton(nint dc)
    {
        double pulse = loadingAnimation ? (1 - Math.Cos(Environment.TickCount64 / 1200.0 * Math.PI * 2)) / 2 : .5;
        uint color = palette.HighContrastMode ? palette.Secondary : SkeletonColor(.08 + pulse * .07);
        int left = Panel.Left + Px(20), width = Panel.Width - Px(40);
        Bar(16, Math.Min(Px(150), width - Px(48)), 24);
        Bar(50, (int)(width * .42), 14);
        Fill(dc, new(Panel.Left + 1, Panel.Top + Px(80), Panel.Right - 1, Panel.Top + Px(80) + 1), palette.Divider);
        Bar(96, (int)(width * .94), 14);
        Bar(122, (int)(width * .82), 14);
        Bar(148, (int)(width * .56), 14);

        void Bar(int top, int barWidth, int height)
        {
            var bounds = new Rect(left, Panel.Top + Px(top), left + Math.Max(1, barWidth), Panel.Top + Px(top + height));
            Rounded(dc, bounds, color, color, Px(4));
        }
    }

    uint SkeletonColor(double amount)
    {
        uint color = 0;
        for (int shift = 0; shift <= 16; shift += 8)
            color |= (uint)Math.Round(((palette.Surface >> shift) & 255) * (1 - amount) +
                ((palette.Text >> shift) & 255) * amount) << shift;
        return color;
    }
}
