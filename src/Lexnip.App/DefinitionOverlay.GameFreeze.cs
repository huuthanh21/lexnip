using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    const uint MouseCapturedMessage = 0x8009;
    const nuint GameFreezeTimer = 44;
    bool freezeGameDuringLookup, freezeEnding;
    IGameFreeze? gameFreeze;
    long freezeDeadline;
    nint mouseCapture;
    internal Func<nint, nint, IGameFreeze?> StartGameFreeze { get; init; } = GameFreeze.TryStart;
    internal Func<nint> FreezeForeground { get; init; } = GetForegroundWindow;

    internal void SetFreezeGameDuringLookup(bool enabled) => InvokeOnThread(() =>
    {
        freezeGameDuringLookup = enabled;
        if (enabled) return;
        bool revealPending = !freezeEnding && gameFreeze is { IsSettled: false };
        ReleaseGameFreeze();
        if (revealPending && controller.State.IsOpen) PresentState(Hwnd);
    });

    Action? RequestMouseFreeze()
    {
        var capture = ++mouseCapture;
        return freezeGameDuringLookup && sourceWindow != 0 && FreezeForeground() == sourceWindow
            ? () => PostMessage(Hwnd, MouseCapturedMessage, capture, 0) : null;
    }

    void OnMouseFrameCaptured(nint capture)
    {
        if (gamepadPhase != GamepadPhase.Idle || capture != mouseCapture || !router.Active) return;
        var state = controller.State;
        if (!state.IsOpen || state is { Error: not null, Context: null }) return;
        TryFreezeGame(sourceWindow, sourceWindow);
    }

    void TryFreezeGame(nint source, nint foreground)
    {
        if (!freezeGameDuringLookup || source == 0 || FreezeForeground() != foreground || gameFreeze is { IsReleased: false }) return;
        if (SetTimer(Hwnd, GameFreezeTimer, 16, 0) == 0) return;
        freezeDeadline = Environment.TickCount64 + 2000;
        gameFreeze = StartGameFreeze(source, foreground);
        freezeEnding = false;
        if (gameFreeze is null) KillTimer(Hwnd, GameFreezeTimer);
    }

    bool GameFreezeCanPresent()
    {
        if (freezeEnding || gameFreeze is not { IsSettled: false }) return true;
        if (Environment.TickCount64 < freezeDeadline) return false;
        ReleaseGameFreeze();
        return true;
    }

    void TickGameFreeze()
    {
        if (!GameFreezeCanPresent()) return;
        KillTimer(Hwnd, GameFreezeTimer);
        PresentState(Hwnd);
    }

    void ReleaseGameFreeze()
    {
        ++mouseCapture;
        freezeEnding = true;
        gameFreeze?.Dispose();
        KillTimer(Hwnd, GameFreezeTimer);
    }
}
