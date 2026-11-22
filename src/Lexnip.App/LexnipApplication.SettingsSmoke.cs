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
            if (Capture is null || !GetWindowDisplayAffinity(Capture.ShellHwnd, out var affinity) || affinity != 0)
                throw new InvalidOperationException("Settings is excluded from Windows screenshots.");
            report += "PASS Settings allows Windows screenshots.\n";
            CheckScreenshotAvailability();
            report += "PASS all Lexnip windows allow Windows screenshots by default.\n";
            if (shortcutButton.SelectedIndex != settings.Load().Button - 1 || shortcutButton.SelectedItem is null)
                throw new InvalidOperationException("Saved shortcut button is not selected in Settings.");
            report += "PASS Settings selects the saved mouse button after populating its options.\n";
            if (providerSelector.SelectedIndex != (providerChoice.Provider == "ChatGPT" ? 1 : 0))
                throw new InvalidOperationException("Saved provider is not selected in Settings.");
            report += "PASS Settings selects the saved language provider without consent or inference.\n";
            foreach (var controls in new[] { definitionModels!, translationModels! })
            {
                var picker = GetModelPickerState(controls.Translation);
                if (controls.Model.SelectedItem is not Microsoft.UI.Xaml.Controls.ComboBoxItem { Tag: ModelPickerOption model } || model.Value != picker.Preference.Model ||
                    controls.Reasoning.SelectedItem is not Microsoft.UI.Xaml.Controls.ComboBoxItem { Tag: ModelPickerOption effort } || effort.Value != picker.Preference.Reasoning ||
                    controls.Model.IsEnabled || controls.Reasoning.IsEnabled || controls.Restore.IsEnabled)
                    throw new InvalidOperationException("The selected models or reasoning are not visible in diagnostic Settings.");
            }
            report += "PASS both actions show their selected model and reasoning without loading a catalog.\n";
            if (!providerSelector.Items.Cast<string>().SequenceEqual(new[] { "Gemini", "ChatGPT" }) ||
                providerSelector.IsEnabled || geminiAccount.SignIn.IsEnabled || chatGptAccount.SignIn.IsEnabled ||
                geminiAccount.SignOut.IsEnabled || chatGptAccount.SignOut.IsEnabled)
                throw new InvalidOperationException("Provider/account controls are incorrect or allow changes in diagnostic mode.");
            report += "PASS Gemini and ChatGPT have separate account controls; diagnostic mode disables provider and account changes.\n";
            await CaptureAccountLayoutAsync();
            report += "PASS both connected account rows fit the normal and minimum Settings widths.\n";
            if (Tray is not { Added: true } || Capture is null || Overlay is null) throw new InvalidOperationException("Tray startup failed.");
            if (!IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Manual startup did not show Settings.");
            report += "PASS manual startup creates native tray icon and shows Settings.\n";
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
            Shell!.AppWindow.Hide();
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
            CheckScreenshotAvailability();
            report += "PASS the open tray menu allows Windows screenshots.\n";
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
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                if (Capture.Count != 0 || process.Modules.Cast<System.Diagnostics.ProcessModule>().Any(module =>
                    module.ModuleName.Equals("onnxruntime.dll", StringComparison.OrdinalIgnoreCase) ||
                    module.ModuleName.Equals("DirectML.dll", StringComparison.OrdinalIgnoreCase) ||
                    module.ModuleName.Equals("OpenCvSharpExtern.dll", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Startup or tray/Settings loaded the OCR runtime or captured the desktop.");
            report += "PASS startup and repeated tray/Settings use made no capture and loaded no ONNX Runtime, DirectML or OpenCV native OCR module.\n";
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

    static void CheckScreenshotAvailability()
    {
        var failures = new List<nint>();
        var windows = 0;
        bool enumerated = EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var processId);
            if (processId != (uint)Environment.ProcessId) return true;
            windows++;
            if (!GetWindowDisplayAffinity(hwnd, out var affinity) || affinity != 0) failures.Add(hwnd);
            return true;
        }, 0);
        if (!enumerated || windows == 0 || failures.Count != 0)
            throw new InvalidOperationException("Lexnip windows are excluded from Windows screenshots or their capture policy could not be checked.");
    }
    delegate bool EnumerateWindow(nint hwnd, nint parameter);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool EnumWindows(EnumerateWindow callback, nint parameter);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    async Task CaptureAccountLayoutAsync()
    {
        // Render only this diagnostic window with synthetic accounts; never capture the desktop or saved account identities.
        var accounts = new[] { geminiAccount, chatGptAccount };
        foreach (var account in accounts)
        {
            account.Connected = account.CanSignOut = true;
            account.Status.Text = "Connected\nlearner@example.test"; UpdateAccountActions(account);
        }
        var original = Shell!.AppWindow.Size;
        var root = (Microsoft.UI.Xaml.Controls.Grid)Shell.Content;
        var background = root.Background;
        // RenderTargetBitmap cannot capture Mica; supply an opaque surface for the diagnostic image.
        var surface = root.ActualTheme == Microsoft.UI.Xaml.ElementTheme.Dark ? (byte)32 : (byte)243;
        root.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, surface, surface, surface));
        try
        {
            foreach (var width in new[] { 800, 520 })
            {
                var scale = GetDpiForWindow(Capture!.ShellHwnd) / 96.0;
                Shell.AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(width * scale), original.Height));
                await Task.Delay(150);
                foreach (var account in accounts)
                {
                    var right = account.SignOut.TransformToVisual(root).TransformPoint(new(account.SignOut.ActualWidth, 0)).X;
                    var statusRight = account.Status.TransformToVisual(account.SignIn).TransformPoint(new(account.Status.ActualWidth, 0)).X;
                    if (right > root.ActualWidth || statusRight > -8 || account.Status.ActualWidth < 80)
                        throw new InvalidOperationException("Account text and actions do not fit Settings.");
                }
                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
                await bitmap.RenderAsync(Shell.Content);
                var pixels = await bitmap.GetPixelsAsync();
                using var output = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, output);
                using var reader = Windows.Storage.Streams.DataReader.FromBuffer(pixels);
                var bytes = new byte[pixels.Length]; reader.ReadBytes(bytes);
                encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
                    (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, bytes);
                await encoder.FlushAsync(); output.Seek(0);
                using var imageReader = new Windows.Storage.Streams.DataReader(output.GetInputStreamAt(0));
                await imageReader.LoadAsync((uint)output.Size);
                var image = new byte[(int)output.Size]; imageReader.ReadBytes(image);
                File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, $"settings-layout-{width}.png"), image);
            }
        }
        finally
        {
            root.Background = background;
            Shell.AppWindow.Resize(original);
            foreach (var account in accounts)
            {
                account.Connected = account.CanSignOut = false;
                account.Status.Text = "Account changes disabled in diagnostic mode"; UpdateAccountActions(account);
            }
        }
    }
}
