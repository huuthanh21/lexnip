using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace Lexnip.App;

internal sealed record OverlayPalette(uint Surface, uint Card, uint Stroke, uint Text, uint Secondary, uint Accent, uint OnAccent, uint Error)
{
    internal bool HighContrastMode { get; init; }
    internal uint ContextHover => HighContrastMode ? Card : Blend(Card, Text, .06);
    internal uint ContextBody => HighContrastMode ? Card : Blend(Card, 0, (Card & 255) > 128 ? .06 : .16);
    static uint Blend(uint background, uint foreground, double amount)
    {
        uint result = 0;
        for (int shift = 0; shift <= 16; shift += 8)
            result |= (uint)Math.Round(((background >> shift) & 255) * (1 - amount) + ((foreground >> shift) & 255) * amount) << shift;
        return result;
    }
    internal uint CefrColor(string level) => HighContrastMode ? Accent : Rgb(level.ToUpperInvariant() switch
    {
        "A1" => 0x287D49, "A2" => 0x227C7C, "B1" => 0x2867B2,
        "B2" => 0x6854BD, "C1" => 0xA52DDA, "C2" => 0xB52F70, _ => 0x606060
    });
    internal uint OnCefr => HighContrastMode ? OnAccent : Rgb(0xFFFFFF);
    internal static uint Rgb(uint hex) => ((hex & 0xff) << 16) | (hex & 0xff00) | ((hex >> 16) & 0xff);
    internal static OverlayPalette SystemTheme()
    {
        // High contrast uses the user's chosen system colors, including button text.
        var contrast = new HighContrast { Size = (uint)Marshal.SizeOf<HighContrast>() };
        if (SystemParametersInfo(0x42, contrast.Size, ref contrast, 0) && (contrast.Flags & 1) != 0)
            return new(GetSysColor(5), GetSysColor(5), GetSysColor(8), GetSysColor(8), GetSysColor(8), GetSysColor(13), GetSysColor(14), GetSysColor(8)) { HighContrastMode = true };
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        bool light = key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        var accent = new UISettings().GetColorValue(light ? UIColorType.AccentDark1 : UIColorType.AccentLight2);
        uint accentColor = (uint)(accent.R | (accent.G << 8) | (accent.B << 16));
        return light
            ? new(Rgb(0xF3F3F3), Rgb(0xFFFFFF), Rgb(0xD6D6D6), Rgb(0x1A1A1A), Rgb(0x606060), accentColor, Rgb(0xFFFFFF), Rgb(0xB3261E))
            : new(Rgb(0x2C2F31), Rgb(0x333638), Rgb(0x292C2E), Rgb(0xF5F5F5), Rgb(0xCBCBCD), accentColor, Rgb(0x141414), Rgb(0xFFB4AB));
    }
    [StructLayout(LayoutKind.Sequential)] struct HighContrast { internal uint Size, Flags; internal nint Scheme; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint action, uint param, ref HighContrast value, uint flags);
    [DllImport("user32.dll")] static extern uint GetSysColor(int index);
}
