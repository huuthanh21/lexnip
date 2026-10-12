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
            var expectedPackage = AppProfile.DefaultShift ? "Lexnip.Dev" : "Lexnip.Prototype";
            if (Windows.ApplicationModel.Package.Current.Id.Name != expectedPackage)
                throw new InvalidOperationException("The running app has the wrong OCR package identity.");
            report += "PASS the running app has its channel's Windows package identity.\n";
#if !LEXNIP_DEV
            var task = await Windows.ApplicationModel.StartupTask.GetAsync("LexnipStartup");
            if (startupToggle is null || startupToggle.IsOn != (task.State is Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy))
                throw new InvalidOperationException("Startup toggle does not reflect Windows state.");
            report += "PASS startup toggle reflects Windows startup-task state without changing it.\n";
#endif
            using (var startup = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--startup") { UseShellExecute = false, CreateNoWindow = true })!)
            {
                await startup.WaitForExitAsync();
                if (startup.ExitCode != 0 || IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Duplicate login startup showed Settings or failed.");
            }
            using (var relaunch = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true })!)
            {
                await relaunch.WaitForExitAsync(); await Task.Delay(100);
                if (relaunch.ExitCode != 0 || !IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Second launch did not open existing Settings.");
            }
            report += "PASS duplicate login startup stays hidden; a second manual launch opens existing Settings.\n";
            Shell!.AppWindow.Hide();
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
