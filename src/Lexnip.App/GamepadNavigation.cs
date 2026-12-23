using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed class GamepadNavigation(Rect monitor)
{
    const double DeadZone = .22;
    double x = monitor.Width / 2, y = monitor.Height / 2, scroll;
    GamepadButtons previous;

    internal Point Pointer => new((int)x, (int)y);
    internal readonly record struct Actions(bool Moved, int Scroll, bool Click, bool Back, bool Released);

    internal Actions Update(GamepadReading reading, double seconds, double scale)
    {
        Point before = Pointer;
        double dx = reading.LeftX, dy = reading.LeftY;
        double magnitude = Math.Sqrt(dx * dx + dy * dy);
        if (magnitude > DeadZone)
        {
            double step = 1000 * scale * seconds * OutsideDeadZone(magnitude) / magnitude;
            x = Math.Clamp(x + dx * step, 0, monitor.Width - 1);
            y = Math.Clamp(y - dy * step, 0, monitor.Height - 1);
        }
        scroll += 650 * scale * seconds * OutsideDeadZone(reading.RightY);
        int pixels = (int)scroll;
        scroll -= pixels;
        var pressed = reading.Buttons & ~previous;
        var released = previous & ~reading.Buttons;
        previous = reading.Buttons;
        var after = Pointer;
        return new(before.X != after.X || before.Y != after.Y, pixels,
            (pressed & GamepadButtons.A) != 0, (pressed & GamepadButtons.B) != 0, (released & GamepadButtons.A) != 0);
    }

    internal static bool IsNeutral(GamepadReading reading) => reading.Buttons == GamepadButtons.None &&
        reading.LeftTrigger < .12 && reading.RightTrigger < .12 &&
        reading.LeftX * reading.LeftX + reading.LeftY * reading.LeftY <= DeadZone * DeadZone &&
        reading.RightX * reading.RightX + reading.RightY * reading.RightY <= DeadZone * DeadZone;

    static double OutsideDeadZone(double value) =>
        Math.CopySign(Math.Clamp((Math.Abs(value) - DeadZone) / (1 - DeadZone), 0, 1), value);
}
