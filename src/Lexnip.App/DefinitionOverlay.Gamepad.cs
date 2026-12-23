using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

internal sealed partial class DefinitionOverlay
{
    const uint GamepadCapturedMessage = 0x8008;
    enum GamepadPhase { Idle, Capturing, Focusing, Active, Releasing }
    GamepadPhase gamepadPhase;
    GamepadInput? gamepad;
    GamepadButtons gamepadButtons;
    int gamepadSlot;
    bool shortcutReady, gamepadControlsReady;
    nint gamepadSource, gamepadFocusWindow, gamepadCapture;
    long gamepadFocusDeadline, lastGamepadTick;
    GamepadNavigation? gamepadNavigation;
    Process? gamepadFocusHandoff;

    internal void SetGamepadShortcut(GamepadShortcut shortcut, Action? save = null)
    {
        InvokeOnThread(() =>
        {
            bool useGuide = shortcut.Buttons == GamepadButtons.Guide;
            bool startTimer = shortcut.Enabled && gamepad is null;
            var replacement = shortcut.Enabled && (startTimer || useGuide != (gamepadButtons == GamepadButtons.Guide))
                ? new GamepadInput(useGuide) : null;
            try
            {
                if (startTimer && SetTimer(Hwnd, GamepadTimer, 16, 0) == 0)
                    throw new InvalidOperationException("Could not start gamepad input.");
                save?.Invoke();
            }
            catch
            {
                if (startTimer) KillTimer(Hwnd, GamepadTimer);
                replacement?.Dispose();
                throw;
            }
            if (gamepadPhase != GamepadPhase.Idle) EndGamepadLookup(restoreFocus: false);
            if (!shortcut.Enabled) { StopGamepadInput(); return; }
            if (replacement is not null)
            {
                gamepad?.Dispose();
                gamepad = replacement;
            }
            gamepadButtons = shortcut.Buttons;
            shortcutReady = false;
        });
    }

    void StopGamepadInput()
    {
        KillTimer(Hwnd, GamepadTimer);
        gamepad?.Dispose();
        gamepad = null;
        shortcutReady = false;
    }

    void TickGamepad()
    {
        if (gamepad is null) return;
        bool guideDown = gamepad.GuideDown;
        if (gamepadPhase == GamepadPhase.Idle)
        {
            bool useGuide = gamepadButtons == GamepadButtons.Guide;
            var reading = useGuide ? null : gamepad.ReadSingleGamepad();
            if (!useGuide && reading is null) { shortcutReady = false; return; }
            var held = useGuide ? (guideDown ? GamepadButtons.Guide : GamepadButtons.None) : reading.GetValueOrDefault().Buttons & gamepadButtons;
            if (held == GamepadButtons.None) shortcutReady = true;
            if (!shortcutReady || held != gamepadButtons) return;
            shortcutReady = false;
            if ((reading ?? gamepad.ReadSingleGamepad()) is not { } selected) return;
            var source = GetForegroundWindow();
            if (GetWindowThreadProcessId(source, out var process) != 0 && process != Environment.ProcessId)
                BeginGamepadLookup(source, selected.Slot);
            return;
        }

        var foreground = GetForegroundWindow();
        var now = Environment.TickCount64;
        if (gamepadPhase is GamepadPhase.Capturing or GamepadPhase.Focusing)
        {
            if (gamepadFocusHandoff is { HasExited: true } worker)
            {
                AppEvidence.Write("gamepad-focus", $"handoffExit={worker.ExitCode}");
                worker.Dispose();
                gamepadFocusHandoff = null;
                foreground = GetForegroundWindow();
            }
            bool ownsFocus = gamepadPhase == GamepadPhase.Focusing && foreground == gamepadFocusWindow;
            if (ownsFocus && gamepadFocusHandoff is not null && now >= gamepadFocusDeadline)
                StopGamepadFocusHandoff();
            if (ownsFocus && gamepadFocusHandoff is null)
            {
                gamepadPhase = GamepadPhase.Active;
                lastGamepadTick = now;
                AppEvidence.Write("gamepad-focus", "result=acquired");
                if (controller.State is { IsOpen: true, Error: null }) TryFreezeGame(gamepadSource, gamepadFocusWindow);
                PresentState(Hwnd);
            }
            else if ((!ownsFocus && foreground != 0 && foreground != gamepadSource &&
                !IsHandoffWindow(foreground) && GetForegroundWindow() == foreground) ||
                (gamepadPhase == GamepadPhase.Focusing && now >= gamepadFocusDeadline))
            {
                AppEvidence.Write("gamepad-focus", "result=not-acquired");
                EndGamepadLookup(restoreFocus: false);
            }
            return;
        }
        if (foreground != gamepadFocusWindow)
        {
            EndGamepadLookup(restoreFocus: false);
            return;
        }
        if (gamepad.ReadGamepad(gamepadSlot) is not { } current)
        {
            EndGamepadLookup(restoreFocus: true);
            return;
        }
        bool neutral = !guideDown && GamepadNavigation.IsNeutral(current);
        if (gamepadPhase == GamepadPhase.Releasing)
        {
            if (neutral) EndGamepadLookup(restoreFocus: true);
            return;
        }

        double seconds = Math.Clamp(now - lastGamepadTick, 0, 50) / 1000.0;
        lastGamepadTick = now;
        if (!gamepadControlsReady)
        {
            gamepadControlsReady = neutral;
            return;
        }
        var navigation = gamepadNavigation!;
        var actions = navigation.Update(current, seconds, Scale);
        hover = navigation.Pointer;
        if (actions.Back)
        {
            if (CancelSelection()) return;
            if (!controller.CloseSelectionDefinition()) RequestGamepadDismiss();
            else if (actions.Moved) InvalidateRect(Hwnd, 0, false);
            return;
        }
        if (captureHidden || !ViewState.IsOpen || !IsWindowVisible(Hwnd)) return;
        var screen = new Point(Monitor.Left + hover.X, Monitor.Top + hover.Y);
        if (actions.Click)
        {
            if (Panel.Contains(hover)) HandleClick(screen);
            else BeginSelection(screen);
        }
        if (actions.Released) FinishSelection(screen);
        else if (actions.Moved) ExtendSelection(screen);
        if (gesture is null && actions.Scroll != 0) ScrollAt(actions.Scroll, hover);
        if (actions.Moved) InvalidateRect(Hwnd, 0, false);
    }

    internal void BeginGamepadLookup(nint foreground, int slot)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(foreground, 2), ref info)) return;
        ReleaseGameFreeze();
        gamepadPhase = GamepadPhase.Capturing;
        gamepadSource = foreground;
        gamepadSlot = slot;
        gamepadControlsReady = false;
        gamepadNavigation = new(info.Monitor);
        var pointer = gamepadNavigation.Pointer;
        PrepareActivation(new(info.Monitor.Left + pointer.X, info.Monitor.Top + pointer.Y), info.Monitor, foreground);
        var capture = ++gamepadCapture;
        _ = controller.ActivateAsync(Cursor, selectionOnly: true,
            onFrameCaptured: () => PostMessage(Hwnd, GamepadCapturedMessage, capture, 0),
            sourceApplication: CaptureSourceApplication(foreground));
    }

    bool GamepadCanPresent() => gamepadPhase is GamepadPhase.Idle or GamepadPhase.Active;

    void RequestGamepadFocus(nint capture)
    {
        if (gamepadPhase != GamepadPhase.Capturing || capture != gamepadCapture) return;
        if (GetForegroundWindow() != gamepadSource)
        {
            EndGamepadLookup(restoreFocus: false);
            return;
        }
        // The frozen frame no longer depends on game focus. A separate regular window
        // can get focus while OCR runs and the no-activate overlay remains hidden.
        gamepadFocusWindow = CreateWindowEx(0x80, "Static", "Lexnip", 0x80000000,
            Monitor.Right - 1, Monitor.Bottom - 1, 1, 1, 0, 0, GetModuleHandle(null), 0);
        Require(gamepadFocusWindow != 0, "gamepad focus window");
        gamepadPhase = GamepadPhase.Focusing;
        gamepadFocusDeadline = Environment.TickCount64 + 750;
        ShowWindow(gamepadFocusWindow, 8);
        bool accepted = SetForegroundWindow(gamepadFocusWindow);
        AppEvidence.Write("gamepad-focus", $"requested={accepted}; visible={IsWindowVisible(gamepadFocusWindow)}");
        if (!accepted) gamepadFocusHandoff = GamepadFocusHandoff.Start(gamepadSource, gamepadFocusWindow);
    }

    bool GamepadOwnsFocus() => gamepadFocusWindow != 0 && GetForegroundWindow() == gamepadFocusWindow;

    bool IsHandoffWindow(nint foreground) => gamepadFocusHandoff is { } worker &&
        GetWindowThreadProcessId(foreground, out var process) != 0 && process == worker.Id;

    void StopGamepadFocusHandoff()
    {
        if (gamepadFocusHandoff is not { } worker) return;
        gamepadFocusHandoff = null;
        try { if (!worker.HasExited) worker.Kill(); }
        catch (InvalidOperationException) { }
        catch (Win32Exception error) { AppEvidence.Write("gamepad-focus", $"handoffStopError={error.NativeErrorCode}"); }
        finally { worker.Dispose(); }
    }

    void CloseGamepadFocusWindow()
    {
        StopGamepadFocusHandoff();
        if (gamepadFocusWindow != 0) DestroyWindow(gamepadFocusWindow);
        gamepadFocusWindow = 0;
    }

    bool RequestGamepadDismiss()
    {
        if (gamepadPhase == GamepadPhase.Idle) return false;
        if (gamepadPhase == GamepadPhase.Releasing) return true;
        if (GamepadOwnsFocus())
        {
            gamepadPhase = GamepadPhase.Releasing;
            if (gameFreeze is { IsSettled: false }) ReleaseGameFreeze();
            StopGamepadFocusHandoff();
            DismissGamepadOverlay();
            return true;
        }
        EndGamepadLookup(restoreFocus: false);
        return true;
    }

    void EndGamepadLookup(bool restoreFocus)
    {
        ReleaseGameFreeze();
        // A suspended window cannot process the focus handoff. Keep Lexnip focused
        // until the helper has resumed the source, without blocking the overlay thread.
        if (restoreFocus && GamepadOwnsFocus() && gameFreeze is { IsReleased: false })
        {
            gamepadPhase = GamepadPhase.Releasing;
            DismissGamepadOverlay();
            return;
        }
        var source = gamepadSource;
        gamepadPhase = GamepadPhase.Idle;
        gamepadNavigation = null;
        gamepadSource = 0;
        DismissGamepadOverlay();
        if (restoreFocus && IsWindow(source) && GamepadOwnsFocus()) SetForegroundWindow(source);
        CloseGamepadFocusWindow();
    }

    void DismissGamepadOverlay()
    {
        router.Active = false;
        ShowWindow(Hwnd, 0);
        if (controller.State.IsOpen) controller.Dismiss();
    }

    void PaintGamepadPointer(nint dc)
    {
        if (gamepadNavigation is not { } navigation) return;
        var pointer = navigation.Pointer;
        int radius = Px(8), dot = Px(2);
        Rounded(dc, new(pointer.X - radius, pointer.Y - radius, pointer.X + radius + 1, pointer.Y + radius + 1),
            0x00101010, 0x00FFFFFF, radius);
        Rounded(dc, new(pointer.X - dot, pointer.Y - dot, pointer.X + dot + 1, pointer.Y + dot + 1),
            0x00FFFFFF, 0x00FFFFFF, dot);
    }
}
