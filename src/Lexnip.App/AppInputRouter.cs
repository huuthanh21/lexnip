using static Lexnip.App.Platform.Native;
namespace Lexnip.App;

internal sealed record ActivationShortcut(int Button = 5, bool Control = true, bool Alt = false, bool Shift = false, bool Windows = false);
internal sealed class AppInputRouter
{
    ActivationShortcut shortcut = new();
    internal ActivationShortcut Shortcut { get => Volatile.Read(ref shortcut); set => Volatile.Write(ref shortcut, value); }
    internal bool Active;
    internal Rect Bounds;
    int swallowed, passed, activationReleases;
    bool esc;
    internal readonly record struct Route(bool Consume, bool Activate = false, bool Click = false);
    internal Route Mouse(uint msg, int xbutton, bool ctrl, bool alt, bool shift, bool win, Point point, bool inputAvailable = true, bool routingEnabled = true)
    {
        var (button, down, up) = msg switch
        {
            0x201 => (1, true, false), 0x202 => (1, false, true),
            0x204 => (2, true, false), 0x205 => (2, false, true),
            0x207 => (3, true, false), 0x208 => (3, false, true),
            0x20B => (xbutton == 2 ? 5 : 4, true, false),
            0x20C => (xbutton == 2 ? 5 : 4, false, true), _ => (0, false, false)
        };
        int bit = 1 << button;
        if (up && (swallowed & bit) != 0)
        {
            swallowed &= ~bit;
            bool activationRelease = (activationReleases & bit) != 0;
            activationReleases &= ~bit;
            return new(true, Click: routingEnabled && !activationRelease && button == 1 && Active && inputAvailable);
        }
        if (up && (passed & bit) != 0)
        {
            passed &= ~bit;
            return new(false, Click: routingEnabled && Active && inputAvailable && button == 1 && !Bounds.Contains(point));
        }
        if (!routingEnabled)
        {
            if (down) passed |= bit;
            return new(false);
        }
        var s = Shortcut;
        if (down && button == s.Button && ctrl == s.Control && alt == s.Alt && shift == s.Shift && win == s.Windows)
        { swallowed |= bit; activationReleases |= bit; Active = true; return new(true, Activate: true); }
        if (Active && inputAvailable && Bounds.Contains(point) && button != 0)
        { if (down) swallowed |= bit; return new(true); }
        if (down) passed |= bit;
        return new(false);
    }
    internal bool Escape(bool down, bool up, bool inputAvailable = true)
    {
        if (down && Active && inputAvailable) { Active = false; esc = true; return true; }
        if (esc && (down || up)) { if (up) esc = false; return true; }
        return false;
    }
}
