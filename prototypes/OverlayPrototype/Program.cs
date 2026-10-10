using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Windowing;
using System.Runtime.InteropServices;

namespace Lexnip.OverlayPrototype;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        using var instance = new Mutex(true, "Local\\Lexnip.OverlayPrototype", out var created);
        if (!created) return 2;
        try
        {
            Evidence.Write("process-start", $"pid={Environment.ProcessId}; mode={string.Join(',', args)}");
            if (args.Contains("--agent-checks")) return AgentChecks.Run();
            WinRT.ComWrappersSupport.InitializeComWrappers();
            if (args.Contains("--ocr-checks")) return OcrChecks.RunAsync().GetAwaiter().GetResult();
            Application.Start(initialization =>
            {
                SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                    Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
                _ = new PrototypeApp(args.Contains("--winui-probe"), args.Contains("--smoke"), args.Contains("--ocr"));
            });
            return Environment.ExitCode;
        }
        catch (Exception e)
        {
            Evidence.Write("fatal", e.ToString());
            return 1;
        }
    }
}

internal sealed class PrototypeApp(bool probe, bool smoke, bool useOcr) : Application
{
    Window? window;
    OverlayHost? host;
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new Window { Title = useOcr ? "Lexnip — ticket 02 OCR prototype" : "Lexnip — ticket 01 prototype" };
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(24), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        panel.Children.Add(new TextBlock { Text = probe ? "WinUI transparent-background probe" : useOcr ? "Monitor OCR and captured context" : "Live overlay/input prototype", FontSize = 24 });
        panel.Children.Add(new TextBlock { Text = useOcr ? "Ctrl + Forward captures the cursor monitor once. Click an outlined word.\nEsc restores game input. Captures/text stay in memory. No AI.\nMinimize this launcher and return to windowed/borderless Disco Elysium." : "Open windowed/borderless Disco Elysium.\nCtrl + Forward opens or refreshes sample targets.\nEsc restores game input. No OCR or AI in this prototype.", TextWrapping = TextWrapping.Wrap });
        if (probe)
        {
            window.Content = panel;
            if (window.AppWindow.Presenter is OverlappedPresenter p) p.SetBorderAndTitleBar(false, false);
            window.AppWindow.Resize(new Windows.Graphics.SizeInt32(600, 300));
            window.Activate();
            // This deliberately tests the ordinary documented XAML transparent background.
            // It does not claim that community compositor workarounds are impossible.
            _ = ProbeChecks.RunAsync(window);
            return;
        }
        MonitorOcr? ocr = null;
        try { if (useOcr) ocr = new MonitorOcr(); }
        catch (Exception e)
        {
            panel.Children.Add(new TextBlock { Text = e.Message, TextWrapping = TextWrapping.Wrap });
            Evidence.Write("ocr-prerequisite-failure", e.Message);
            window.Content = panel; window.AppWindow.Resize(new Windows.Graphics.SizeInt32(720, 420)); window.Activate(); return;
        }
        host = new OverlayHost(ocr);
        host.LauncherHwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        Native.SetWindowDisplayAffinity(host.LauncherHwnd, 0x11);
        host.QuitRequested = () => window.DispatcherQueue.TryEnqueue(() => window.Close());
        host.Start();
        panel.Children.Add(new TextBlock { Text = "Hooks installed. Minimize this window and switch to the game.\nDiagnostics: " + Evidence.Path, TextWrapping = TextWrapping.Wrap });
        var quit = new Button { Content = "Quit prototype" };
        quit.Click += (_, _) => window.Close();
        panel.Children.Add(quit);
        if (useOcr)
        {
            var details = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = $"Identity: {ocr!.Identity}\nEnglish OCR: {ocr.Languages}\nMaximum image dimension: {ocr.MaximumDimension}\n\nReady for explicit activation." };
            host.DetailsChanged = text => window.DispatcherQueue.TryEnqueue(() => details.Text = text);
            panel.Children.Add(details);
        }
        window.Content = new ScrollViewer { Content = panel };
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(760, useOcr ? 720 : 360));
        window.Closed += (_, _) => { host.Dispose(); Evidence.Write("quit", "overlay destroyed; mouse and keyboard hooks removed"); };
        window.Activate();
        if (smoke) _ = SmokeAsync();
    }
    async Task SmokeAsync()
    {
        try
        {
            await Task.Delay(600);
            if (useOcr)
            {
                Native.GetCursorPos(out var cursor); var monitor = Native.MonitorBounds(cursor);
                using var fixture = new LiveFixture(monitor) { OcrText = "Harbor lamps flickered in the rain.\nA weary detective watched the empty street." };
                fixture.ChangeColor(0x00FFFFFF);
                var hwnd = host!.LauncherHwnd;
                Native.GetWindowRect(hwnd, out var launcher);
                Native.SetWindowPos(hwnd, -1, launcher.Left, launcher.Top, launcher.Width, launcher.Height, 0x0010);
                Native.SendMessage(host.Hwnd, OverlayHost.ActivateMessage, monitor.Right - 20, monitor.Bottom - 20);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (host.Snapshot == null && watch.ElapsedMilliseconds < 15000) await Task.Delay(25);
                if (host.Snapshot == null || !host.Snapshot.Words.Any(w => w.Text.Contains("Harbor", StringComparison.OrdinalIgnoreCase)) ||
                    host.Snapshot.Words.Any(w => w.Text.Contains("Lexnip", StringComparison.OrdinalIgnoreCase) || w.Text.Contains("Identity", StringComparison.OrdinalIgnoreCase)) ||
                    !Native.IsWindowVisible(hwnd)) throw new InvalidOperationException("Visible WinUI launcher capture exclusion/restoration failed.");
                Evidence.Write("ocr-shell-check", $"PASS visible WinUI launcher and native overlay excluded; launcher restored; totalMs={host.Snapshot.TotalMs:F1}");
                // Exercise real shell Quit while another capture has been dispatched.
                Native.SendMessage(host.Hwnd, OverlayHost.ActivateMessage, monitor.Right - 20, monitor.Bottom - 20);
            }
            Evidence.Write("shell-smoke", "WinUI window launched and native hooks installed; closing through normal Window.Closed lifecycle");
        }
        catch (Exception e) { Environment.ExitCode = 1; Evidence.Write("shell-smoke-failure", e.ToString()); }
        finally { window!.Close(); }
    }
}

internal static class Evidence
{
    // Development output is writable and excluded from Git. Keeping diagnostics here
    // avoids inherited packaged-parent AppData virtualization during agent launches.
    internal static readonly string Path = System.IO.Path.Combine(AppContext.BaseDirectory, "prototype-diagnostics.log");
    internal static void Write(string kind, string detail)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        lock (Path) File.AppendAllText(Path, $"{DateTimeOffset.Now:O} {kind}: {detail}{Environment.NewLine}");
    }
}
