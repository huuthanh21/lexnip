using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static async Task RunGamepadChecksAsync()
    {
        var point = new Point(-50, 100);
        var snapshot = new OcrSnapshot([new CapturedLine([new("harbor", new(-80, 80, -20, 120))])], 200, 200, 0, 0, 0);
        var capture = new GamepadCapture(snapshot);
        var provider = new DelayedProvider();
        using var lookup = new LookupController(capture, provider);
        bool frameReady = false;
        await lookup.ActivateAsync(point, selectionOnly: true, onFrameCaptured: () =>
            frameReady = lookup.State is { Mode: LookupMode.Selection, IsLoading: true, Snapshot: null }, sourceApplication: new("witcher2.exe", "The Witcher 2"));
        Check(frameReady && capture.SelectionCount == 1 && capture.DirectCount == 0 &&
            lookup.State.Mode == LookupMode.Selection && lookup.State.Context is null,
            "gamepad activation reports its frozen frame before OCR results and always enters selection");
        var definition = lookup.SelectAsync(point);
        await provider.Started.Task;
        Check(lookup.CloseSelectionDefinition() && provider.Cancellation.IsCancellationRequested &&
            ReferenceEquals(lookup.State.Snapshot, snapshot) && lookup.State.SelectedTarget is null && lookup.State.Context is null &&
            lookup.State.SourceApplication == new Lexnip.Connection.LookupApplication("witcher2.exe", "The Witcher 2"),
            "gamepad Back clears the pending target and keeps the frozen snapshot and source application");
        provider.Finish("harbor"); await definition;
        Check(lookup.State.Definition is null && lookup.State.Meaning.Length == 0 && !lookup.CloseSelectionDefinition() && capture.SelectionCount == 1,
            "late definition cannot reopen selection content and a second Back finds no definition to close");
        lookup.Dismiss();
        Check(!lookup.State.IsOpen && lookup.State.Snapshot is null && lookup.State.SourceApplication is null,
            "exiting gamepad selection releases the snapshot and source application");

        var navigation = new GamepadNavigation(new(-150, 0, 50, 200));
        Check(navigation.Pointer.X == 100 && navigation.Pointer.Y == 100, "gamepad pointer starts at the center in monitor coordinates");
        GamepadReading reading = new(0, GamepadButtons.None, .05, -.03, 0, .1, 0, 0);
        var drift = navigation.Update(reading, .05, 1);
        Check(!drift.Moved && drift.Scroll == 0 && GamepadNavigation.IsNeutral(reading), "small gamepad stick drift cannot move or scroll");
        var active = reading with { LeftX = 1, LeftY = 1, RightY = -1, Buttons = GamepadButtons.A };
        var step = navigation.Update(active, .05, 1);
        Check(step.Moved && step.Scroll < 0 && step.Click && navigation.Pointer.X > 100 && navigation.Pointer.Y < 100,
            "gamepad left stick moves the pointer and right stick scrolls independently of A");
        Check(navigation.Update(active, .05, 1) is { Click: false, Released: false } &&
            navigation.Update(active with { Buttons = GamepadButtons.B }, .05, 1) is { Back: true, Released: true } &&
            !navigation.Update(active with { Buttons = GamepadButtons.B }, .05, 1).Back,
            "held A and B do not repeat their actions or skip selection on Back");
        Check(!GamepadNavigation.IsNeutral(active with { Buttons = GamepadButtons.None }) && GamepadNavigation.IsNeutral(default),
            "focus handoff requires released buttons and centered sticks");
        Check(navigation.Pointer.X < 200 && navigation.Pointer.Y >= 0, "gamepad pointer remains inside the captured monitor");
        Check(new GamepadShortcut() is { Enabled: false, Buttons: GamepadButtons.Guide } &&
            GamepadSettings.IsValid(new(true, GamepadButtons.LB | GamepadButtons.RB)) &&
            !GamepadSettings.IsValid(new(true, GamepadButtons.Guide | GamepadButtons.RB)),
            "gamepad is off by default and Guide cannot be part of a chord");
        RunGamepadStorageChecks();
        CheckGamepadMousePassthrough();
        await CheckGamepadCaptureFailureAsync(snapshot, point);
    }

    static void CheckGamepadMousePassthrough()
    {
        var mouse = new AppInputRouter { Bounds = new(0, 0, 200, 200) };
        var point = new Point(100, 100);
        Check(mouse.Mouse(0x20B, 2, true, false, false, false, point).Activate &&
            mouse.Mouse(0x20C, 2, true, false, false, false, point, routingEnabled: false) is { Consume: true, Click: false },
            "gamepad lookup balances a mouse activation press intercepted before it opened");
        Check(mouse.Mouse(0x20B, 2, true, false, false, false, point, routingEnabled: false) is { Consume: false, Activate: false } &&
            mouse.Mouse(0x20C, 2, true, false, false, false, point) is { Consume: false, Click: false },
            "mouse shortcut passes through during gamepad lookup even when routing resumes before release");
    }

    static async Task CheckGamepadCaptureFailureAsync(OcrSnapshot snapshot, Point point)
    {
        var failed = new GamepadCapture(snapshot) { FailAfterFrame = true };
        using var lookup = new LookupController(failed, new FailureProvider());
        await lookup.ActivateAsync(point, selectionOnly: true);
        await lookup.RetryAsync(allowRecapture: false);
        Check(lookup.State.Error is not null && failed.SelectionCount == 1, "gamepad capture Retry cannot recapture the defocused monitor");

        failed.FailAfterFrame = false;
        await lookup.ActivateAsync(point, selectionOnly: true);
        await lookup.SelectAsync(point);
        await lookup.RetryAsync(allowRecapture: false);
        Check(ReferenceEquals(lookup.State.Snapshot, snapshot) && lookup.State.Definition is not null && failed.SelectionCount == 2,
            "gamepad definition Retry works without recapturing the snapshot");
    }

    sealed class GamepadCapture(OcrSnapshot snapshot) : IMonitorCapture
    {
        internal int SelectionCount, DirectCount;
        internal bool FailAfterFrame;
        public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct)
        { DirectCount++; return Task.FromResult(snapshot); }
        public Task<OcrSnapshot> CaptureSelectionAsync(Point monitorPoint, CancellationToken ct, Action? onFrameCaptured)
        {
            SelectionCount++;
            onFrameCaptured?.Invoke();
            return FailAfterFrame ? Task.FromException<OcrSnapshot>(new InvalidOperationException("OCR fixture failed.")) : Task.FromResult(snapshot);
        }
    }
}
