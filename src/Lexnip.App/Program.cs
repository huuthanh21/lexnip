using Microsoft.UI.Xaml;
namespace Lexnip.App;
internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        using var instance = new Mutex(true, "Local\\Lexnip.OverlayPrototype", out var created);
        if (!created) return 2;
        try
        {
            if (args.Contains("--agent-checks")) return AgentChecks.RunAsync().GetAwaiter().GetResult();
            if (args.Contains("--translation-smoke")) return AgentChecks.RunTranslationNativeCheckAsync().GetAwaiter().GetResult();
            WinRT.ComWrappersSupport.InitializeComWrappers();
            if (args.Contains("--selection-smoke"))
            {
                Application.Start(initialization =>
                {
                    SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
                    _ = new SelectionSmokeApplication();
                });
                return Environment.ExitCode;
            }
            Application.Start(initialization =>
            {
                SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                    Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
                _ = new LexnipApplication(args.Contains("--smoke"), args.Contains("--settings-smoke"));
            });
            return Environment.ExitCode;
        }
        catch (Exception error)
        {
            AppEvidence.Write("fatal", error is Lexnip.Connection.ConnectionFailure f ? f.Category + "/" + f.Code : error.GetType().Name);
            if (args.Contains("--translation-smoke")) File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "translation-native-error.txt"), error.Message);
            return 1;
        }
    }
}
