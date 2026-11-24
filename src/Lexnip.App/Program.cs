using Microsoft.UI.Xaml;
namespace Lexnip.App;
internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == AgentChecks.GameFreezeFixtureCommand)
            return AgentChecks.RunGameFreezeFixture(args);
        if (args.Length > 0 && args[0] == AgentChecks.GameFreezeOwnerCommand)
            return AgentChecks.RunGameFreezeTestOwner(args);
        if (args.Length > 0 && args[0] == Platform.GameFreeze.Command)
            return Platform.GameFreeze.Run(args);
        if (args.Length > 0 && args[0] == Platform.GamepadFocusHandoff.Command)
            return Platform.GamepadFocusHandoff.Run(args);
        if (args.Contains("--ocr-checks")) return AgentChecks.RunOcrOnlyAsync().GetAwaiter().GetResult();
        if ((args.Length == 2 || args.Length == 3 && args[2] == "--warm") && args[0] == "--activation-latency")
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            return AgentChecks.RunActivationLatency(args[1], args.Length == 3);
        }
        if ((args.Length == 3 || args.Length == 5 && args[3] == "--engine" ||
            args.Length == 7 && args[3] == "--engine" && args[5] == "--gpu-failure") && args[0] == "--ocr-lifetime-checks")
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            return AgentChecks.RunOcrLifetimeAsync(args[1], args[2], args.Length >= 5 ? args[4] : "auto",
                args.Length == 7 ? args[6] : null).GetAwaiter().GetResult();
        }
        if (args.Length >= 3 && args[0] == "--ocr-image")
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            return AgentChecks.RunOcrImageAsync(args[1], args[2], args[3..]).GetAwaiter().GetResult();
        }
        using var instance = new Mutex(true, AppProfile.MutexName, out var created);
        if (args.Contains("--quit")) return created || InstanceControl.Send(InstanceControl.QuitMessage) ? 0 : 2;
        if (!created)
        {
            if (args.Any(arg => arg.EndsWith("-checks") || arg.EndsWith("-smoke") || arg == "--ui-preview")) return 2;
            return args.Contains("--startup") || InstanceControl.Send(InstanceControl.ShowSettingsMessage) ? 0 : 2;
        }
        var diagnostic = args.Contains("--agent-checks") ? "agent-checks.txt" : args.Contains("--activation-checks") ? "activation-checks.txt" : args.Contains("--translation-smoke") ? "translation-native-smoke.txt" : null;
        if (diagnostic is not null) File.WriteAllText(Path.Combine(AppContext.BaseDirectory, diagnostic), "RUNNING; no completed result for this run.\n");
        try
        {
            if (args.Contains("--activation-checks")) return AgentChecks.RunActivationOnlyAsync().GetAwaiter().GetResult();
            if (args.Contains("--agent-checks")) return AgentChecks.RunAsync().GetAwaiter().GetResult();
            if (args.Contains("--translation-smoke")) return AgentChecks.RunTranslationNativeCheckAsync().GetAwaiter().GetResult();
            WinRT.ComWrappersSupport.InitializeComWrappers();
            var showSettings = args.Contains("--show-settings") ||
                !args.Contains("--startup") && !args.Contains("--smoke") && !args.Contains("--selection-smoke");
            Application.Start(initialization =>
            {
                SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                    Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
                _ = new LexnipApplication(args.Contains("--smoke"), args.Contains("--settings-smoke"), args.Contains("--ui-preview"), args.Contains("--selection-smoke"), showSettings);
            });
            return Environment.ExitCode;
        }
        catch (Exception error)
        {
            AppEvidence.Write("fatal", error is Lexnip.Connection.ConnectionFailure f ? f.Category + "/" + f.Code : error.GetType().Name);
            if (diagnostic is not null) File.WriteAllText(Path.Combine(AppContext.BaseDirectory, diagnostic), "FAIL " + error.Message + "\n");
            if (args.Contains("--translation-smoke")) File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "translation-native-error.txt"), error.Message);
            return 1;
        }
    }
}
