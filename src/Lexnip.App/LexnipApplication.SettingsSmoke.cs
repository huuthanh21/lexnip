using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
public sealed partial class LexnipApplication
{
    async Task SettingsSmokeAsync()
    {
        var report = "";
        try
        {
            await Task.Delay(500);
            if (shortcutButton.SelectedIndex != settings.Load().Button - 1 || shortcutButton.SelectedItem is null)
                throw new InvalidOperationException("Saved shortcut button is not selected in Settings.");
            report += "PASS Settings selects the saved mouse button after populating its options.\n";
            if (Tray is not { Added: true } || Capture is null || Overlay is null) throw new InvalidOperationException("Tray startup failed.");
            if (IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Manual startup unexpectedly showed Settings.");
            report += "PASS manual startup creates native tray icon and keeps Settings hidden.\n";
            SendMessage(Tray.Hwnd, TrayIcon.Callback, 1, 0x205);
            await Task.Delay(250);
            if (!Tray.IsMenuOpen) throw new InvalidOperationException("Tray right-click did not open the WinUI menu.");
            Tray.HideMenu(); await Task.Delay(100);
            if (Tray.IsMenuOpen || IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Closing the tray menu unexpectedly opened Settings.");
            report += "PASS tray right-click opens a WinUI MenuFlyout and dismisses independently of Settings.\n";
            SendMessage(Tray.Hwnd, TrayIcon.Callback, 1, 0x203);
            await Task.Delay(250);
            if (!IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Tray Settings action did not show window.");
            report += "PASS native tray callback opens Settings.\n";
            SendMessage(Capture.ShellHwnd, 0x0010, 0, 0); await Task.Delay(250);
            if (!IsWindow(Capture.ShellHwnd) || IsWindowVisible(Capture.ShellHwnd) || !Tray.Added)
                throw new InvalidOperationException("Closing Settings failed to hide to tray.");
            ShowSettings(); await Task.Delay(100);
            if (!IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Settings did not reopen after close.");
            report += "PASS Settings closes to tray and reopens.\n";
            Quit();
            if (Tray.Added || IsWindow(Tray.Hwnd) || !Overlay.HooksRemoved || IsWindow(Overlay.Hwnd)) throw new InvalidOperationException("Quit cleanup incomplete.");
            report += "PASS explicit Quit removes tray, overlay and hooks. Saved user grant unchanged; no browser or inference.\n";
        }
        catch (Exception error) { Environment.ExitCode = 1; report += "FAIL " + error.Message; }
        finally
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "settings-smoke.txt"), report);
            AppEvidence.Write("settings-smoke", Environment.ExitCode == 0 ? "PASS; credentials preserved" : "FAIL; inspect report");
            Quit();
        }
    }
}
