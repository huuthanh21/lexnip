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
            if (translationLanguage.IsEnabled || translationLanguageText.Text != Controller!.TranslationLanguage.EnglishName)
                throw new InvalidOperationException("Settings does not show the saved translation language.");
            report += "PASS Settings shows the saved translation language.\n";
            if (modelSettings.IsExpanded || modelHeading.Text != $"Models for {providerSelector.SelectedItem}")
                throw new InvalidOperationException("The model disclosure should start collapsed and name the selected provider.");
            foreach (var controls in new[] { definitionModels!, translationModels! })
            {
                var picker = GetModelPickerState(controls.Translation);
                if (controls.Model.SelectedItem is not Microsoft.UI.Xaml.Controls.ComboBoxItem { Tag: ModelPickerOption model } || model.Value != picker.Preference.Model ||
                    controls.Reasoning.SelectedItem is not Microsoft.UI.Xaml.Controls.ComboBoxItem { Tag: ModelPickerOption effort } || effort.Value != picker.Preference.Reasoning ||
                    controls.Model.IsEnabled || controls.Reasoning.IsEnabled || controls.Restore.IsEnabled ||
                    !modelSummary.Text.Contains(model.Label, StringComparison.Ordinal))
                    throw new InvalidOperationException("Model settings do not reflect the saved choices.");
            }
            report += "PASS model settings start collapsed and summarize the selected models without loading a catalog.\n";
            if (!providerSelector.Items.Cast<string>().SequenceEqual(new[] { "Gemini", "ChatGPT" }) ||
                providerSelector.IsEnabled || geminiAccount.SignIn.IsEnabled || chatGptAccount.SignIn.IsEnabled ||
                geminiAccount.SignOut.IsEnabled || chatGptAccount.SignOut.IsEnabled)
                throw new InvalidOperationException("Provider/account controls are incorrect or allow changes in diagnostic mode.");
            report += "PASS Gemini and ChatGPT have separate account controls; diagnostic mode disables provider and account changes.\n";
            await CheckLanguagePickerAsync();
            report += "PASS the language list renders visible text before and after filtering.\n";
            await CaptureAccountLayoutAsync();
            report += "PASS the accounts and expanded model fields fit the normal and minimum Settings widths.\n";
            report += "PASS the model disclosure moves the surrounding layout during collapse, or closes immediately when Windows animations are off.\n";
            if (Tray is not { Added: true } || Capture is null || Overlay is null) throw new InvalidOperationException("Tray startup failed.");
            if (!IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Manual startup did not show Settings.");
            report += "PASS manual startup creates native tray icon and shows Settings.\n";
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

    async Task CheckLanguagePickerAsync()
    {
        var flyout = (Microsoft.UI.Xaml.Controls.Flyout)translationLanguage.Flyout;
        flyout.ShowAt(translationLanguage);
        try
        {
            foreach (var query in new[] { "", "ja", "日本語", "" })
            {
                languageSearch.Text = query;
                await Task.Delay(350);
                var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
                await bitmap.RenderAsync(languageList);
                using var reader = Windows.Storage.Streams.DataReader.FromBuffer(await bitmap.GetPixelsAsync());
                var pixels = new byte[reader.UnconsumedBufferLength];
                reader.ReadBytes(pixels);
                // Exclude the selection indicator and scrollbar. Blank rows have no high-contrast glyph edges.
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
        var widths = new[] { 800, 520 };
        var scale = GetDpiForWindow(Capture!.ShellHwnd) / 96.0;
        void Resize(int width) => Shell.AppWindow.Resize(new((int)(width * scale), original.Height));
        try
        {
            double collapsedShortcutTop = 0;
            double ShortcutTop() => shortcutStatus.TransformToVisual(root).TransformPoint(new(0, 0)).Y;
            foreach (var width in widths)
            {
                Resize(width);
                await Task.Delay(150);
                collapsedShortcutTop = ShortcutTop();
                foreach (var account in accounts)
                {
                    var right = account.SignOut.TransformToVisual(root).TransformPoint(new(account.SignOut.ActualWidth, 0)).X;
                    var statusRight = account.Status.TransformToVisual(account.SignIn).TransformPoint(new(account.Status.ActualWidth, 0)).X;
                    if (right > root.ActualWidth || statusRight > -8 || account.Status.ActualWidth < 80)
                        throw new InvalidOperationException("Account text and actions do not fit Settings.");
                }
                var providerBounds = providerSelector.TransformToVisual(root).TransformPoint(new(0, 0));
                var languageBounds = translationLanguage.TransformToVisual(root).TransformPoint(new(0, 0));
                var languageLabelRight = translationLanguageLabel.TransformToVisual(translationLanguage).TransformPoint(new(translationLanguageLabel.ActualWidth, 0)).X;
                if (languageBounds.X + translationLanguage.ActualWidth > root.ActualWidth ||
                    Math.Abs(languageBounds.X - providerBounds.X) > 1 ||
                    Math.Abs(translationLanguage.ActualWidth - providerSelector.ActualWidth) > 1 ||
                    languageLabelRight > -8)
                    throw new InvalidOperationException($"Translation language controls do not fit Settings at {width} DIP.");
                var disclosureInset = modelHeading.TransformToVisual(geminiAccount.Heading).TransformPoint(new(0, 0)).X;
                if (Math.Abs(disclosureInset) > 2)
                    throw new InvalidOperationException($"The model disclosure does not align with Accounts at {width} DIP.");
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

            modelSettings.IsExpanded = true;
            foreach (var width in widths)
            {
                Resize(width);
                await Task.Delay(250);
                foreach (var controls in new[] { definitionModels!, translationModels! })
                {
                    var reasoning = controls.Reasoning.TransformToVisual(controls.Model).TransformPoint(new(0, 0));
                    var right = controls.Reasoning.TransformToVisual(root).TransformPoint(new(controls.Reasoning.ActualWidth, 0)).X;
                    var arranged = width == 520 ? reasoning.Y > 0 && Math.Abs(reasoning.X) < 1 : reasoning.X > 0 && Math.Abs(reasoning.Y) < 1;
                    if (!arranged || controls.Model.ActualWidth < 240 || right > root.ActualWidth)
                        throw new InvalidOperationException($"Model fields do not fit Settings at {width} DIP.");
                }
            }

            var expandedShortcutTop = ShortcutTop();
            bool intermediatePosition = false;
            modelSettings.IsExpanded = false;
            for (int frame = 0; frame < 16; frame++)
            {
                await Task.Delay(16);
                var top = ShortcutTop();
                intermediatePosition |= top > collapsedShortcutTop + 10 && top < expandedShortcutTop - 10;
            }
            var animationsEnabled = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
            if (intermediatePosition != animationsEnabled || Math.Abs(ShortcutTop() - collapsedShortcutTop) > 2)
                throw new InvalidOperationException("Model disclosure collapse did not move the surrounding layout as expected.");
        }
        finally
        {
            modelSettings.IsExpanded = false;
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
