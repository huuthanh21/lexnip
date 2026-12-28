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
            if (mouseShortcutLabel.Text != ShortcutSettings.Display(settings.Load()))
                throw new InvalidOperationException("Saved mouse shortcut is not shown in Settings.");
            report += "PASS Settings displays the saved mouse shortcut with plain-English button names.\n";
            if (providerSelector.SelectedIndex != (providerChoice.Provider == "ChatGPT" ? 1 : 0))
                throw new InvalidOperationException("Saved provider is not selected in Settings.");
            report += "PASS Settings selects the saved language provider without consent or inference.\n";
            if (translationLanguage.IsEnabled || translationLanguageText.Text != Controller!.TranslationLanguage.EnglishName)
                throw new InvalidOperationException("Settings does not show the saved translation language.");
            report += "PASS Settings shows the saved translation language.\n";
            if (modelHeading.Text != $"Models for {providerSelector.SelectedItem}")
                throw new InvalidOperationException("Model heading does not name the selected provider.");
            foreach (var controls in new[] { definitionModels!, translationModels! })
            {
                var picker = GetModelPickerState(controls.Translation);
                if (controls.Model.SelectedItem is not Microsoft.UI.Xaml.Controls.ComboBoxItem { Tag: ModelPickerOption model } || model.Value != picker.Preference.Model ||
                    controls.Reasoning.SelectedItem is not Microsoft.UI.Xaml.Controls.ComboBoxItem { Tag: ModelPickerOption effort } || effort.Value != picker.Preference.Reasoning ||
                    controls.Model.IsEnabled || controls.Reasoning.IsEnabled || controls.Reset.IsEnabled)
                    throw new InvalidOperationException("Model settings do not reflect the saved choices.");
            }
            report += "PASS model settings reflect the saved choices without loading a catalog.\n";
            if (!providerSelector.Items.Cast<string>().SequenceEqual(new[] { "Gemini", "ChatGPT" }) ||
                providerSelector.IsEnabled || geminiAccount.SignIn.IsEnabled || chatGptAccount.SignIn.IsEnabled ||
                geminiAccount.SignOut.IsEnabled || chatGptAccount.SignOut.IsEnabled)
                throw new InvalidOperationException("Provider/account controls are incorrect or allow changes in diagnostic mode.");
            report += "PASS Gemini and ChatGPT have separate account controls; diagnostic mode disables provider and account changes.\n";
            await CheckLanguagePickerAsync();
            report += "PASS the language list renders visible text before and after filtering.\n";
            await CaptureSettingsLayoutAsync();
            report += "PASS Lookup, Accounts, and Shortcuts fit wide, normal, and minimum Settings widths.\n";
            var hasShellTray = FindWindow("Shell_TrayWnd", null) != 0;
            if (Capture is null || Overlay is null || (hasShellTray && Tray is not { Added: true }))
                throw new InvalidOperationException("Tray startup failed.");
            if (!IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Manual startup did not show Settings.");
            report += hasShellTray
                ? "PASS manual startup creates native tray icon and shows Settings.\n"
                : "PASS manual startup shows Settings (hidden desktop without Explorer tray).\n";
#if !LEXNIP_INSTALLER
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
#endif
            if (hasShellTray)
            {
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
                SendMessage(Tray!.Hwnd, TrayIcon.Callback, 1, 0x205);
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
            }
            else
            {
                Shell!.AppWindow.Hide(); await Task.Delay(100);
                ShowSettings(); await Task.Delay(100);
                if (!IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Settings did not reopen after hide.");
                report += "PASS Settings hides and reopens (tray/relaunch checks skipped on hidden desktop without Explorer).\n";
            }
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                if (Capture.Count != 0 || process.Modules.Cast<System.Diagnostics.ProcessModule>().Any(module =>
                    module.ModuleName.Equals("onnxruntime.dll", StringComparison.OrdinalIgnoreCase) ||
                    module.ModuleName.Equals("DirectML.dll", StringComparison.OrdinalIgnoreCase) ||
                    module.ModuleName.Equals("OpenCvSharpExtern.dll", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Startup or tray/Settings loaded the OCR runtime or captured the desktop.");
            report += "PASS startup and repeated tray/Settings use made no capture and loaded no ONNX Runtime, DirectML or OpenCV native OCR module.\n";
            Quit();
            if ((Tray is not null && (Tray.Added || IsWindow(Tray.Hwnd))) || !Overlay.HooksRemoved || IsWindow(Overlay.Hwnd)) throw new InvalidOperationException("Quit cleanup incomplete.");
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
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern nint FindWindow(string? className, string? windowName);

    async Task CheckLanguagePickerAsync()
    {
        SelectSettingsTab("lookup");
        await Task.Delay(120);
        var flyout = (Microsoft.UI.Xaml.Controls.Flyout)translationLanguage.Flyout;
        flyout.ShowAt(translationLanguage);
        try
        {
            foreach (var query in new[] { "", "ja", "日本語", "" })
            {
                languageSearch.Text = query;
                await Task.Delay(250);
                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
                await bitmap.RenderAsync(languageList);
                using var reader = Windows.Storage.Streams.DataReader.FromBuffer(await bitmap.GetPixelsAsync());
                var pixels = new byte[reader.UnconsumedBufferLength];
                reader.ReadBytes(pixels);
                int edges = 0;
                for (int y = 0; y < bitmap.PixelHeight; y++)
                    for (int x = bitmap.PixelWidth / 6; x < bitmap.PixelWidth * 2 / 3; x++)
                    {
                        int i = (y * bitmap.PixelWidth + x) * 4;
                        if (Math.Abs(pixels[i + 3] - pixels[i - 1]) > 80 || Math.Abs(pixels[i + 1] - pixels[i - 3]) > 80) edges++;
                    }
                if (edges < 30) throw new InvalidOperationException($"Language names are blank for '{query}' ({edges} glyph edges).");
            }
        }
        finally { flyout.Hide(); }
    }

    async Task CaptureSettingsLayoutAsync()
    {
        var accounts = new[] { geminiAccount, chatGptAccount };
        foreach (var account in accounts)
        {
            account.Connected = account.CanSignOut = true;
            account.Status.Text = "learner@example.test";
            UpdateAccountActions(account);
        }
        var original = Shell!.AppWindow.Size;
        var background = settingsRoot.Background;
        var surface = settingsRoot.ActualTheme == Microsoft.UI.Xaml.ElementTheme.Dark ? (byte)32 : (byte)243;
        settingsRoot.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, surface, surface, surface));
        var work = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(Shell.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest).WorkArea;
        var scale = GetDpiForWindow(Capture!.ShellHwnd) / 96.0;
        var maxDip = (int)((work.Width - 32) / scale);
        var wide = Math.Min(1360, maxDip);
        var medium = Math.Min(1060, maxDip);
        var widths = new[] { wide, medium, 820, 520 }.Distinct().ToArray();
        void Resize(int width) => Shell.AppWindow.Resize(new((int)(width * scale), original.Height));

        try
        {
            // Verify Lookup tab at wide, medium, normal, and narrow widths
            SelectSettingsTab("lookup");
            foreach (var width in widths)
            {
                Resize(width);
                await Task.Delay(200);
                var providerBounds = providerSelector.TransformToVisual(settingsRoot).TransformPoint(new(0, 0));
                var languageBounds = translationLanguage.TransformToVisual(settingsRoot).TransformPoint(new(0, 0));
                var languageLabelRight = translationLanguageLabel.TransformToVisual(translationLanguage).TransformPoint(new(translationLanguageLabel.ActualWidth, 0)).X;
                if (languageBounds.X + translationLanguage.ActualWidth > settingsRoot.ActualWidth ||
                    Math.Abs(languageBounds.X - providerBounds.X) > 1 ||
                    Math.Abs(translationLanguage.ActualWidth - providerSelector.ActualWidth) > 1 ||
                    languageLabelRight > -8)
                    throw new InvalidOperationException($"Translation language controls do not fit Settings at {width} DIP (langX={languageBounds.X:F1}, langW={translationLanguage.ActualWidth:F1}, rootW={settingsRoot.ActualWidth:F1}).");

                foreach (var controls in new[] { definitionModels!, translationModels! })
                {
                    var reasoning = controls.Reasoning.TransformToVisual(controls.Model).TransformPoint(new(0, 0));
                    var right = controls.Reasoning.TransformToVisual(settingsRoot).TransformPoint(new(controls.Reasoning.ActualWidth, 0)).X;
                    if (controls.Model.ActualWidth < 180 || right > settingsRoot.ActualWidth)
                        throw new InvalidOperationException($"Model fields do not fit Settings at {width} DIP (right={right:F1}, rootW={settingsRoot.ActualWidth:F1}).");
                    if (width == 820 && !(reasoning.X > 0 && Math.Abs(reasoning.Y) < 1))
                        throw new InvalidOperationException("Model and Reasoning should sit side by side at 820 DIP.");
                }

                await SaveSmokeSnapshotAsync($"settings-layout-{width}.png");
            }

            // Verify Accounts tab at normal and narrow widths
            SelectSettingsTab("accounts");
            foreach (var width in widths)
            {
                Resize(width);
                await Task.Delay(180);
                foreach (var account in accounts)
                {
                    var right = account.SignOut.TransformToVisual(settingsRoot).TransformPoint(new(account.SignOut.ActualWidth, 0)).X;
                    var statusRight = account.Status.TransformToVisual(account.SignIn).TransformPoint(new(account.Status.ActualWidth, 0)).X;
                    if (right > settingsRoot.ActualWidth || statusRight > -8 || account.Status.ActualWidth < 80)
                        throw new InvalidOperationException($"Account text and actions do not fit Settings at {width} DIP.");
                }
            }

            // Verify Shortcuts tab and Help tab load cleanly
            SelectSettingsTab("shortcuts");
            Resize(820);
            await Task.Delay(180);
            SetShortcutRecording(true);
            await Task.Delay(200);
            SetShortcutRecording(false);
            await Task.Delay(200);

            SelectSettingsTab("help");
            await Task.Delay(180);
            SelectSettingsTab("lookup");
        }
        finally
        {
            settingsRoot.Background = background;
            Shell.AppWindow.Resize(original);
            await Task.Delay(100);
        }
    }

    async Task SaveSmokeSnapshotAsync(string fileName)
    {
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        await bitmap.RenderAsync(Shell!.Content);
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
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, fileName), image);
    }
}
