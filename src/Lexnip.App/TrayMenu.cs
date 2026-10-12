using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Windowing;
using Lexnip.App.Platform;

namespace Lexnip.App;

// A tiny tool window anchors an actual WinUI MenuFlyout at the tray's screen position.
// Its lifecycle is independent of Settings, which may never have been shown.
internal sealed class TrayMenu : IDisposable
{
    readonly Window window;
    readonly Grid anchor = new();
    readonly MenuFlyout flyout = new() { Placement = FlyoutPlacementMode.TopEdgeAlignedRight };
    bool pending, disposed;
    internal bool IsOpen => flyout.IsOpen;
    internal void Hide() => flyout.Hide();

    internal TrayMenu(Action settings, Action quit, bool excludeFromCapture)
    {
        window = new Window { Title = AppProfile.Name + " tray menu", Content = anchor };
        window.AppWindow.IsShownInSwitchers = false;
        var presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false; presenter.IsMaximizable = false; presenter.IsMinimizable = false;
        presenter.PreferredMinimumWidth = presenter.PreferredMinimumHeight = 1;
        presenter.IsAlwaysOnTop = true; window.AppWindow.SetPresenter(presenter);
        window.AppWindow.Resize(new(1, 1));
        var open = new MenuFlyoutItem { Text = "Settings", Icon = new FontIcon { Glyph = "\uE713" } };
        var exit = new MenuFlyoutItem { Text = "Quit " + AppProfile.Name, Icon = new FontIcon { Glyph = "\uE7E8" } };
        open.Click += (_, _) => settings(); exit.Click += (_, _) => quit();
        flyout.Items.Add(open); flyout.Items.Add(new MenuFlyoutSeparator()); flyout.Items.Add(exit);
        flyout.Closed += (_, _) => { if (!disposed) window.AppWindow.Hide(); };
        anchor.Loaded += (_, _) => OpenPending();
        window.Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && flyout.IsOpen) flyout.Hide();
        };
        if (excludeFromCapture) Native.SetWindowDisplayAffinity(WinRT.Interop.WindowNative.GetWindowHandle(window), 0x11);
    }

    internal void Show(Native.Point point)
    {
        if (disposed) return;
        if (flyout.IsOpen) { flyout.Hide(); return; }
        var display = DisplayArea.GetFromPoint(new(point.X, point.Y), DisplayAreaFallback.Nearest);
        var work = display.WorkArea;
        window.AppWindow.Move(new(Math.Clamp(point.X, work.X, work.X + work.Width - 1), Math.Clamp(point.Y, work.Y, work.Y + work.Height - 1)));
        pending = true; window.Activate();
        if (anchor.IsLoaded) anchor.DispatcherQueue.TryEnqueue(OpenPending);
    }
    void OpenPending()
    {
        if (!pending || disposed) return;
        pending = false; flyout.ShowAt(anchor);
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true; flyout.Hide(); window.Close();
    }
}
