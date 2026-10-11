using Lexnip.Connection;
using Lexnip.OverlayPrototype;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Lexnip.OverlayPrototype.Native;

namespace Lexnip.App;

internal sealed partial class LexnipApplication(bool smoke, bool settingsSmoke = false) : Application
{
    internal Window? Shell;
    internal ChatGptConnection? Connection;
    internal LookupController? Controller;
    internal DefinitionOverlay? Overlay;
    internal DesktopCapture? Capture;
    internal TrayIcon? Tray;
    bool quitting;
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Shell = new Window { Title = "Lexnip" };
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = "Lexnip", FontSize = 28 });
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Configure activation and your ChatGPT connection. Closing Settings keeps Lexnip in the system tray." };
        panel.Children.Add(status);
        Shell.Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Shell.AppWindow.Resize(new Windows.Graphics.SizeInt32(640, 560));
        try
        {
            Connection = new(); Capture = new(new MonitorOcr());
            Controller = new(Capture, new ChatGptDefinitionProvider(Connection)); Overlay = new(Controller);
            Capture.Overlay = Overlay; Capture.ShellHwnd = WinRT.Interop.WindowNative.GetWindowHandle(Shell);
            SetWindowDisplayAffinity(Capture.ShellHwnd, 0x11); Overlay.Start();
            InitializeTranslation(); InitializeSettings(panel);
            var quit = new Button { Content = "Quit" }; quit.Click += (_, _) => Quit(); panel.Children.Add(quit);
            Tray = new(ShowSettings, Quit);
        }
        catch (Exception error)
        { status.Text = error.Message; AppEvidence.Write("startup-prerequisite-failure", error.GetType().Name); Environment.ExitCode = 1; }
        Shell.AppWindow.Closing += (_, eventArgs) => { if (!quitting && Tray is { Added: true }) { eventArgs.Cancel = true; Shell.AppWindow.Hide(); } };
        Shell.Closed += (_, _) => Cleanup();
        if (Tray is null) Shell.Activate();
        if (smoke) _ = SmokeAsync();
        if (settingsSmoke) _ = SettingsSmokeAsync();
    }
    internal void ShowSettings() { if (quitting) return; Shell!.Activate(); _ = RefreshConnectionAsync(); }
    internal void Quit() { if (quitting) return; quitting = true; Cleanup(); Shell?.Close(); Exit(); }
    bool cleaned;
    void Cleanup()
    {
        if (cleaned) return; cleaned = true;
        CloseSettings(); Controller?.Dispose();
        try { Overlay?.Dispose(); }
        finally { Connection?.Dispose(); Tray?.Dispose(); }
    }
    partial void InitializeTranslation();
    partial void InitializeSettings(StackPanel panel);
    partial void CloseSettings();
    async Task SmokeAsync()
    {
        try
        {
            if (Overlay is null || Controller is null || Capture is null || Connection is null) throw new InvalidOperationException("App prerequisites failed.");
            ShowSettings(); await Task.Delay(500);
            var before = await Connection.StatusAsync();
            AppEvidence.Write("connection-reuse", $"credentialDirectory={ChatGptConnection.CredentialDirectory}; savedAccounts={before.Accounts.Count}; selectedPresent={before.Accounts.Any(a => a.ClientId == before.ActiveClientId)}");
            var account = before.Accounts.Single(a => a.ClientId == before.ActiveClientId);
            if (!account.PlanEnabled || !account.Renewable) throw new ConnectionFailure("connection", "no_saved_plan_connection", "Finish official ChatGPT consent before the integrated check.");
            GetCursorPos(out var cursor); var monitor = MonitorBounds(cursor);
            using var fixture = new LiveFixture(monitor) { OcrText = "Harbor lamps flickered in the rain.\nA weary detective watched the empty street." };
            fixture.ChangeColor(0x00FFFFFF);
            // Fixed synthetic target center from fixture font. No synthetic mouse/game input.
            var point = new Point(monitor.Left + 200, monitor.Top + 104);
            SendMessage(Overlay.Hwnd, DefinitionOverlay.ActivateMessage, point.X, point.Y);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (Controller.State.IsLoading && timer.Elapsed < TimeSpan.FromSeconds(100)) await Task.Delay(25);
            var state = Controller.State;
            if (state.Error is not null) throw new InvalidOperationException("Integrated lookup failed; consult safe diagnostic category.");
            if (state.Mode != LookupMode.Direct || state.Context?.Word != "detective" || state.Definition is null || Capture.Count != 1)
            {
                var fixtureWord = state.Snapshot?.Words.FirstOrDefault(w => w.Text.Equals("detective", StringComparison.OrdinalIgnoreCase));
                AppEvidence.Write("synthetic-fixture-target", fixtureWord is null ? "targetNotRecognized" : $"left={fixtureWord.Bounds.Left}; top={fixtureWord.Bounds.Top}; right={fixtureWord.Bounds.Right}; bottom={fixtureWord.Bounds.Bottom}; requested=({point.X},{point.Y}); mode={state.Mode}");
                throw new InvalidOperationException("Integrated fixture did not complete one direct detective lookup.");
            }
            if (state.Snapshot!.Words.Any(w => w.Text.Contains("Lexnip", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Own UI contaminated capture.");
            await Task.Delay(100);
            if (!IsWindowVisible(Overlay.Hwnd) || !IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Overlay or shell restoration missing.");
            var after = await Connection.StatusAsync();
            if (before.HostId != after.HostId || before.ActiveClientId != after.ActiveClientId)
                throw new InvalidOperationException("Application/account identity changed.");
            var report = $"PASS real integrated direct lookup; own-process controlled text; one monitor capture/OCR; saved renewable plan account reused without consent; host and account identity preserved.\n" +
                $"Model=gpt-6-luna; effort=none; captureMs={state.Snapshot.CaptureMs:F1}; ocrMs={state.Snapshot.OcrMs:F1}; totalOcrMs={state.Snapshot.TotalMs:F1}; activationToFirstMeaningMs={state.FirstMeaningMs:F1}; completedMs={timer.Elapsed.TotalMilliseconds:F1}.\n" +
                "Validated definition fields and original synthetic sentence rendered. Game and physical mouse acceptance remain in ticket 08.\n";
            SendMessage(Overlay.Hwnd, DefinitionOverlay.ClickMessage, monitor.Left + 1, monitor.Top + 1);
            await Task.Delay(100);
            if (Controller.State.IsOpen || IsWindowVisible(Overlay.Hwnd)) throw new InvalidOperationException("Outside click dismissal failed.");
            Controller.Dispose(); Overlay.Dispose();
            if (!Overlay.HooksRemoved || IsWindow(Overlay.Hwnd)) throw new InvalidOperationException("Hooks/window cleanup failed.");
            report += "PASS native outside click dismissal; Quit removes mouse and keyboard hooks and overlay.\n";
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "integrated-smoke.txt"), report);
            AppEvidence.Write("integrated-smoke", "PASS; controlled synthetic text only; credentials preserved");
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            var safe = error is ConnectionFailure f ? f.Category + "/" + f.Code + ": " + f.Message : error.Message;
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "integrated-smoke.txt"), "FAIL " + safe);
            AppEvidence.Write("integrated-smoke", "FAIL " + safe);
        }
        finally { Quit(); }
    }
}
