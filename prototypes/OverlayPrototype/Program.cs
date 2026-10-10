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
            if (args.Contains("--agent-checks")) return AgentChecks.Run();
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(initialization =>
            {
                SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                    Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
                _ = new PrototypeApp(args.Contains("--winui-probe"), args.Contains("--smoke"));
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

internal sealed class PrototypeApp(bool probe, bool smoke) : Application
{
    Window? window;
    OverlayHost? host;
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new Window { Title = "Lexnip — ticket 01 prototype" };
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(24), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        panel.Children.Add(new TextBlock { Text = probe ? "WinUI transparent-background probe" : "Live overlay/input prototype", FontSize = 24 });
        panel.Children.Add(new TextBlock { Text = "Open windowed/borderless Disco Elysium.\nCtrl + Forward opens or refreshes sample targets.\nEsc restores game input. No OCR or AI in this prototype.", TextWrapping = TextWrapping.Wrap });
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
        host = new OverlayHost();
        host.QuitRequested = () => window.DispatcherQueue.TryEnqueue(() => window.Close());
        host.Start();
        panel.Children.Add(new TextBlock { Text = "Hooks installed. Minimize this window and switch to the game.\nDiagnostics: " + Evidence.Path, TextWrapping = TextWrapping.Wrap });
        var quit = new Button { Content = "Quit prototype" };
        quit.Click += (_, _) => window.Close();
        panel.Children.Add(quit);
        window.Content = panel;
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(680, 360));
        window.Closed += (_, _) => { host.Dispose(); Evidence.Write("quit", "overlay destroyed; mouse and keyboard hooks removed"); };
        window.Activate();
        if (smoke) _ = SmokeAsync();
    }
    async Task SmokeAsync()
    {
        await Task.Delay(600);
        Evidence.Write("shell-smoke", "WinUI window launched and native hooks installed; closing through normal Window.Closed lifecycle");
        window!.Close();
    }
}

internal static class Evidence
{
    internal static readonly string Path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lexnip", "prototype", "overlay.log");
    internal static void Write(string kind, string detail)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        lock (Path) File.AppendAllText(Path, $"{DateTimeOffset.Now:O} {kind}: {detail}{Environment.NewLine}");
    }
}
