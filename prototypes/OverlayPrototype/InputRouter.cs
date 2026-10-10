namespace Lexnip.OverlayPrototype;

// Coordinates are physical virtual-screen pixels throughout. Only drawing sizes scale with DPI.
internal sealed class InputRouter
{
    internal bool Active;
    internal Native.Rect Bounds;
    internal int ConsumedDown, ConsumedUp, PassedForward, Activations, BlankClicks;
    int swallowed, passed;
    bool escSwallowed;

    internal readonly record struct Route(bool Consume, bool Activate = false, bool Select = false);
    internal Route Mouse(uint msg, int xbutton, bool ctrl, Native.Point point)
    {
        var (button, down, up) = msg switch
        {
            0x201 => (1, true, false), 0x202 => (1, false, true),
            0x204 => (2, true, false), 0x205 => (2, false, true),
            0x207 => (4, true, false), 0x208 => (4, false, true),
            0x20B => (xbutton == 2 ? 16 : 8, true, false),
            0x20C => (xbutton == 2 ? 16 : 8, false, true),
            _ => (0, false, false)
        };
        if (up && (swallowed & button) != 0)
        {
            swallowed &= ~button; ConsumedUp++;
            // Select on release so Quit cannot remove the hook halfway through its click.
            return new(true, Select: button == 1 && Active);
        }
        // Don't orphan a down that already reached the underlying application.
        if (up && (passed & button) != 0) { passed &= ~button; return new(false); }
        if (down && button == 16 && ctrl)
        {
            swallowed |= button; Active = true; Activations++; ConsumedDown++;
            return new(true, Activate: true);
        }
        if (Active && Bounds.Contains(point) && button != 0)
        {
            if (down) { swallowed |= button; ConsumedDown++; }
            if (up) ConsumedUp++;
            return new(true);
        }
        if (down) passed |= button;
        if (button == 16) PassedForward++;
        return new(false);
    }
    internal bool Escape(bool down, bool up)
    {
        if (down && Active) { Active = false; escSwallowed = true; return true; }
        if (escSwallowed && (down || up)) { if (up) escSwallowed = false; return true; }
        return false;
    }
}
