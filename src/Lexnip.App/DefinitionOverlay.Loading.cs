using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    const nuint LoadingTimer = 42;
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
        int left = Panel.Left + Px(18), width = Panel.Width - Px(36);
        Bar(18, Math.Min(Px(144), width - Px(52)), 24);
        Bar(54, (int)(width * .42), 12);
        Bar(92, (int)(width * .94), 14);
        Bar(118, (int)(width * .83), 14);
        Bar(144, (int)(width * .57), 14);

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
