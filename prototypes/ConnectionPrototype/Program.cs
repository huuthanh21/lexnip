using System.Windows;
using Lexnip.Connection;

namespace ConnectionPrototype;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--checks")) return AgentChecks.RunAsync().GetAwaiter().GetResult();
            if (args.Contains("--probe")) return ProbeAsync(args).GetAwaiter().GetResult();
            if (args.Contains("--verify-reuse")) return VerifyReuseAsync(args.Contains("--renew")).GetAwaiter().GetResult();
            var app = new Application();
            using var connection = new ChatGptConnection();
            Evidence.Write("process-start", new { mode = "window" });
            var preferredIndex = Array.IndexOf(args, "--preferred-model");
            var preferred = preferredIndex >= 0 && preferredIndex + 1 < args.Length ? args[preferredIndex + 1] : null;
            var window = new CheckWindow(connection, args.Contains("--sign-in"), preferred);
            var smokeOk = true;
            if (args.Contains("--smoke"))
            {
                window.Loaded += async (_, _) =>
                {
                    await Task.Delay(1200);
                    smokeOk = window.SmokeReady;
                    Evidence.Write("window-smoke", new { visible = window.IsVisible, ready = smokeOk, noSignInOrInference = true });
                    File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "last-check.txt"), smokeOk ? "PASS native check window visible; sample source/buttons ready; translation initially disabled; no auth/inference triggered." : "FAIL native window smoke");
                    window.Close();
                };
            }
            app.Run(window);
            Evidence.Write("process-exit", new { connectionPreserved = true });
            return smokeOk ? 0 : 1;
        }
        catch (Exception ex) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "last-check.txt"), Evidence.SafeFailure(ex)); return 1; }
    }

    private static async Task<int> VerifyReuseAsync(bool renew)
    {
        using var connection = new ChatGptConnection();
        Evidence.Write("process-start", new { mode = "fresh-process-reuse", renew });
        var status = await connection.StatusAsync();
        var account = status.Accounts.Single(a => a.ClientId == status.ActiveClientId);
        if (!account.PlanEnabled || !account.Renewable || account.Model is null)
            throw new ConnectionFailure("connection", "incomplete_connection", "Finish sign-in, select a model, and establish renewable plan permission first.");
        if (renew)
        {
            var verificationStore = new SecureStore();
            SavedAccount before;
            using (var lease = await verificationStore.LockAsync(default))
                before = verificationStore.Load().Accounts.Single(a => a.ClientId == account.ClientId);
            var renewal = await connection.RenewAsync(true);
            Evidence.Write("token-renewal", new { renewal.Renewed, renewal.ExpiresAt, renewal.EarliestRefreshAt });
            if (!renewal.Renewed)
                throw new ConnectionFailure("connection", "renewal_not_due", "OpenAI's earliest renewal time has not arrived. Retry this check after that time.");
            SavedState persisted;
            using (var lease = await verificationStore.LockAsync(default)) persisted = verificationStore.Load();
            var after = persisted.Accounts.Single(a => a.ClientId == account.ClientId);
            var accessTokenReplaced = after.AccessToken.Length > 0 && after.AccessToken != before.AccessToken;
            var refreshTokenReplaced = after.RefreshToken.Length > 0 && after.RefreshToken != before.RefreshToken;
            var identityPreserved = persisted.HostId == status.HostId && persisted.ActiveClientId == account.ClientId &&
                after.Subject == before.Subject && after.ClientId == before.ClientId;
            var choicePreserved = after.Model == before.Model && after.ModelEffort == before.ModelEffort;
            var metadataPersisted = after.ExpiresAt == renewal.ExpiresAt &&
                after.EarliestRefreshAt == renewal.EarliestRefreshAt && after.PlanEnabled;
            // Booleans only: never log old/new credentials, hashes, or account subject.
            Evidence.Write("renewal-persistence-verified", new
                { accessTokenReplaced, refreshTokenReplaced, identityPreserved, choicePreserved, metadataPersisted });
            if (!(accessTokenReplaced && refreshTokenReplaced && identityPreserved && choicePreserved && metadataPersisted))
                throw new ConnectionFailure("connection", "renewal_verification_failed",
                    "Renewal returned, but rotating-token replacement or persisted identity could not be verified.");
        }
        var models = await connection.ModelsAsync();
        Evidence.Write("models-discovered", new { models });
        var probe = new DefinitionProbe();
        var result = await connection.DefineAsync(Samples.All[0], probe.Append);
        DefinitionProbe.Validate(result.Text, Samples.All[0].Word);
        Evidence.Result("fresh-process-definition", account.Model, 0, result, probe.FirstDefinitionMs);
        // Built-in synthetic sample only, intentionally exposed for the attended feasibility quality check.
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "last-check.txt"),
            $"Fresh process completed using saved encrypted credentials; no new consent. Renewal requested: {renew}\n" +
            $"Model: {account.Model}\nFirst definition: {probe.FirstDefinitionMs:F1} ms; completed: {result.CompletedMs:F1} ms\n{result.Definition!.DisplayText()}\n");
        return 0;
    }

    private static async Task<int> ProbeAsync(string[] args)
    {
        using var connection = new ChatGptConnection();
        Evidence.Write("process-start", new { mode = "real-definition-probe" });
        var info = await connection.StatusAsync();
        var account = info.Accounts.Single(a => a.ClientId == info.ActiveClientId);
        var models = await connection.ModelsAsync();
        Evidence.Write("models-discovered", new { models });
        var modelArg = Array.IndexOf(args, "--model");
        var requested = modelArg >= 0 && modelArg + 1 < args.Length ? args[modelArg + 1] : account.Model;
        var effortArg = Array.IndexOf(args, "--effort");
        var effort = effortArg >= 0 && effortArg + 1 < args.Length ? args[effortArg + 1] : null;
        var model = requested is null ? models.First() : models.FirstOrDefault(m => m.Slug == requested)
            ?? throw new ConnectionFailure("inference", "model_not_available", "The requested candidate is absent from the live catalog.");
        var report = new List<string> { $"Real completed synthetic-sample definitions; candidate model: {model.Slug}" };
        for (var index = 0; index < Samples.All.Length; index++)
        {
            var probe = new DefinitionProbe();
            var result = await connection.DefineAsync(Samples.All[index], probe.Append, model: model.Slug, reasoningEffort: effort);
            DefinitionProbe.Validate(result.Text, Samples.All[index].Word);
            Evidence.Result("definition-probe", model.Slug, index, result, probe.FirstDefinitionMs);
            report.Add($"Sample {index}; first definition: {probe.FirstDefinitionMs:F1} ms; completed: {result.CompletedMs:F1} ms\n{result.Definition!.DisplayText()}");
        }
        if (args.Contains("--translation"))
        {
            var translated = await connection.TranslateAsync(Samples.All[0], model: model.Slug, reasoningEffort: effort);
            Evidence.Result("explicit-translation-probe", model.Slug, 0, translated);
            report.Add($"Explicit translation of sample 0; first text: {translated.FirstTextMs:F1} ms; completed: {translated.CompletedMs:F1} ms\n{translated.Text}");
        }
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "last-check.txt"), report);
        return 0;
    }
}
