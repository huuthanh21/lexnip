using System.Net;
using Lexnip.Connection;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
internal static partial class AgentChecks
{
    static async Task RunSettingsChecksAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Lexnip-settings-check-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Check(new ShortcutSettings(path).Load() == AppProfile.DefaultShortcut, "fresh settings use the channel's default shortcut");
            Check(ChatGptConnection.CredentialDirectory == Path.Combine(AppProfile.DataDirectory, "connection"), "app settings and protected connection use the same isolated channel profile");
            Check(!AppEvidence.Path.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase), "runtime logs are outside replaceable application binaries");
            var binding = new ActivationShortcut(3, false, true, true);
            new ShortcutSettings(path).Save(binding);
            Check(new ShortcutSettings(path).Load() == binding, "shortcut persists through fresh settings instance");
            var freezePath = Path.Combine(directory, "game-freeze.json");
            var freeze = new GameFreezeSettings(freezePath);
            Check(!freeze.Load(), "freezing the foreground app is off by default");
            freeze.Save(true);
            Check(new GameFreezeSettings(freezePath).Load() && new ShortcutSettings(path).Load() == binding,
                "the global freeze option persists independently of activation shortcuts");
            freeze.Save(false);
            Check(!new GameFreezeSettings(freezePath).Load(), "turning off the freeze option persists");
            File.WriteAllText(freezePath, "{broken");
            Check(!freeze.Load(), "unreadable freeze settings do not opt the user in");
            var providerPath = Path.Combine(directory, "provider.json");
            var providers = new ProviderSettings(providerPath);
            Check(providers.Load().Provider == "Antigravity", "fresh profiles use Gemini for definitions and translation");
            var provider = new ProviderChoice("ChatGPT"); providers.Save(provider);
            Check(new ProviderSettings(providerPath).Load() == provider && new ShortcutSettings(path).Load() == binding,
                "provider choice persists independently of the shortcut");
            File.WriteAllText(providerPath, "{broken");
            Check(providers.Load().Provider == "Antigravity", "damaged provider settings recover to the default");
            Check(!ShortcutSettings.IsValid(new(1, false)) && ShortcutSettings.IsValid(new(4, false)), "unmodified primary clicks are rejected while Back can activate");
            var router = new AppInputRouter { Shortcut = binding }; var point = new Point(5, 5);
            Check(!router.Mouse(0x20B, 2, true, false, false, false, point).Consume, "old Ctrl + Forward stops being consumed after rebinding");
            Check(!router.Mouse(0x207, 0, true, true, true, false, point).Activate, "extra modifier does not activate exact chord");
            Check(router.Mouse(0x207, 0, false, true, true, false, point).Activate, "new Middle chord activates immediately");
            router.Shortcut = new();
            Check(router.Mouse(0x208, 0, false, false, false, false, point) is { Consume: true, Click: false }, "rebound held activation retains consumed release");
            var store = new SecureStore(Path.Combine(directory, "connection"));
            var account = new SavedAccount { ClientId = "oaiapp_fixture", Subject = "fixture-subject", Email = "fixture@example.test", AccessToken = "synthetic-access", RefreshToken = "synthetic-refresh", IdToken = "synthetic-id", Scopes = ["chatgpt.tokens.use.direct"], ExpiresAt = DateTimeOffset.UtcNow.AddHours(1), Model = "gpt-6-luna", ModelEffort = "none" };
            var state = new SavedState { ActiveClientId = account.ClientId, PendingClientId = "fixture-pending", Accounts = [account] }; store.Save(state);
            var http = new SettingsHttp();
            using var connection = new ChatGptConnection(http, store.DirectoryPath);
            Check((await connection.ModelsAsync()).Single().Slug == "gpt-6-luna", "isolated synthetic connection can request authenticated models");
            var geminiDirectory = Path.Combine(directory, "gemini");
            var geminiStore = new AntigravityStore(geminiDirectory);
            var geminiGrant = new AntigravityAccount("synthetic-google-access", "synthetic-google-refresh", DateTimeOffset.UtcNow.AddHours(1),
                "fixture-project", AntigravityConnection.DefaultEndpoint, "fixture@example.test", "fixture-client", "fixture-secret");
            geminiStore.Save(geminiGrant);
            using (var language = new LanguageProvider(connection, new AntigravityConnection(new SettingsHttp(), geminiDirectory)))
            {
                foreach (var choice in new[] { new ProviderChoice("ChatGPT"), new ProviderChoice("Antigravity"), new ProviderChoice("ChatGPT") })
                {
                    language.Configure(choice);
                    if (!(await language.StatusAsync(CancellationToken.None)).Connected)
                        throw new InvalidOperationException("Switching providers lost the Gemini connection.");
                    await language.WarmAsync(CancellationToken.None);
                }
                Check(geminiStore.Load() == geminiGrant && (await connection.StatusAsync()).Accounts.Single() is { Renewable: true, PlanEnabled: true },
                    "switching either provider preserves both authenticated accounts and keeps Gemini available while ChatGPT is selected");
                await language.SignOutAsync(CancellationToken.None);
                Check(!(await language.StatusAsync(CancellationToken.None)).Connected &&
                    (await connection.StatusAsync()).Accounts.Single() is { Renewable: true, PlanEnabled: true },
                    "Gemini can sign out while ChatGPT is selected without clearing the ChatGPT connection");
            }
            await connection.SignOutAsync();
            var signedOut = await connection.StatusAsync();
            Check(signedOut.HostId == state.HostId && signedOut.ActiveClientId == account.ClientId && signedOut.Accounts.Single() is { Renewable: false, PlanEnabled: false, Model: "gpt-6-luna" }, "signout removes usable grant while preserving host registration and model");
            try { await connection.ModelsAsync(); throw new InvalidOperationException("Signed out request succeeded."); }
            catch (ConnectionFailure failure) { Check(failure.Category == "connection" && http.Calls == 1, "signed out request visibly fails before network without provider fallback"); }
            var returning = new OAuthAttempt(state.HostId, "http://127.0.0.1:1234/auth/callback", store.Load().Accounts.Single());
            var query = OAuthAttempt.ParseQuery(new Uri(returning.AuthorizationUrl()).Query);
            Check(query["client_id"] == account.ClientId && !query.ContainsKey("id_token_hint") && query["prompt"] == "consent" && store.Load().PendingClientId is null, "reconnect reuses same client with fresh consent and no token hint or pending grant");
            Check(!store.Load().Accounts.Any(a => a.AccessToken.Length > 0 || a.RefreshToken.Length > 0 || a.IdToken.Length > 0), "signout clears all retained tokens in isolated DPAPI document");
            // Simulated successful consent writes the same registered account back; no browser/user grant touched.
            store.Save(state);
            using var fresh = new ChatGptConnection(new SettingsHttp(), store.DirectoryPath);
            Check((await fresh.ModelsAsync()).Single().Slug == "gpt-6-luna", "isolated reconnected credentials work in a fresh connection instance");
            await RunModelChecksAsync(directory);
        }
        finally { Directory.Delete(directory, true); }
    }
    sealed class SettingsHttp : HttpMessageHandler
    {
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            if (request.Headers.Authorization?.Parameter != "synthetic-access") throw new InvalidOperationException("Unexpected synthetic credential.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"models\":[{\"slug\":\"gpt-6-luna\",\"display_name\":\"Luna\",\"visibility\":\"list\",\"default_reasoning_level\":\"balanced\",\"supported_reasoning_levels\":[{\"effort\":\"balanced\"},{\"effort\":\"fast\"}]}]}") });
        }
    }
}
