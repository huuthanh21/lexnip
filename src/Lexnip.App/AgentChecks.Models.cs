using System.Net;
using System.Text.Json;
using Lexnip.Connection;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static async Task RunModelChecksAsync(string directory)
    {
        var path = Path.Combine(directory, "model-test-settings.json");
        var storage = new ProviderSettings(path);
        File.WriteAllText(path, "{\"Provider\":\"ChatGPT\"}");
        var chat = storage.Load();
        Check(ModelSelection.Resolve(chat, false, []) == ("gpt-6-luna", null) && ModelSelection.Resolve(chat, true, []) == ("gpt-6.1-sol", null),
            "old provider settings retain distinct ChatGPT default models and leave reasoning automatic before discovery");
        var saved = chat.With(false, new("gpt-6.1-terra", "balanced"));
        var gemini = (saved with { Provider = "Antigravity" }).With(true, new(Reasoning: "medium"));
        storage.Save(gemini);
        var restored = storage.Load();
        Check(restored == gemini && ModelSelection.Resolve(restored, false, []) == ("gemini-helium-low", "low") &&
            ModelSelection.Resolve(restored, true, []) == ("gemini-helium-low", "low") &&
            ModelSelection.Resolve(restored with { Provider = "ChatGPT" }, false, []) == ("gpt-6.1-terra", "balanced") &&
            ModelSelection.Resolve(restored with { Provider = "ChatGPT" }, true, []) == ("gpt-6.1-sol", null),
            "model and reasoning choices persist independently across both actions and both providers");

        AvailableModel[] chatModels = [new("gpt-6.1-terra", "GPT-6.1 Terra", "fast", [new("fast"), new("balanced")]),
            new("gpt-6.2-sol", "GPT-6.2-Sol", "deep", [new("deep"), new("maximum")]), new("gpt-future", "Future")];
        var chatReady = new ModelCatalogSnapshot(chatModels, ModelCatalogStatus.Ready);
        var chatSettings = saved.With(true, new("gpt-6.2-sol"));
        Check(ModelSelection.Picker(chatSettings, false, chatReady).Reasoning.Select(option => option.Label).SequenceEqual(["Fast (Default)", "Balanced"]) &&
            ModelSelection.Picker(chatSettings, true, chatReady).Reasoning.Select(option => option.Label).SequenceEqual(["Deep (Default)", "Maximum"]),
            "Terra and Sol expose distinct reasoning choices supplied by their catalog rather than a model table");
        var ready = new ModelCatalogSnapshot([new("gemini-helium", "Gemini Helium", ReasoningOptions:
                [new("low", "gemini-helium-low"), new("medium", "gemini-helium-medium"), new("high", "gemini-helium-high"), new("xhigh", "gemini-helium-xhigh")], DefaultModelSlug: "gemini-helium-low"),
            new("gemini-4-hydrogen", "Gemini 4 Hydrogen", ReasoningOptions: [new("low", "gemini-4-hydrogen-low"), new("high", "gemini-4-hydrogen-high")], DefaultModelSlug: "gemini-4-hydrogen-low"),
            new("gemini-future", "Gemini Future"), new("gemini-sample", "Gemini Sample", ReasoningOptions:
                [new("fast", "gemini-sample-native-a"), new("deep", "gemini-sample-native-b")], DefaultModelSlug: "gemini-sample-native-a")], ModelCatalogStatus.Ready);
        var helium = ModelSelection.Picker(restored, true, ready);
        Check(helium.Models[0].Label == "Gemini Helium (Default)" &&
            helium.Reasoning.Select(option => option.Label).SequenceEqual(["Low (Default)", "Medium", "High", "Xhigh"]) &&
            ModelSelection.Resolve(restored.With(true, new(Reasoning: "high", GeminiModelSlug: "gemini-3.8-flash-tiered")), true, ready.Models)
                == ("gemini-helium-high", "high"),
            "Helium exposes listed thinking levels and routes effort-only choices through the new default");
        var picker = ModelSelection.Picker(restored.With(true, new("gemini-4-hydrogen", "medium")), true, ready);
        Check(picker.Models.Select(option => option.Label).SequenceEqual(["Gemini Helium (Default)", "Gemini 4 Hydrogen", "Gemini Future", "Gemini Sample"]) &&
            picker.Reasoning.Select(option => option.Label).SequenceEqual(["Low (Default)", "High", "Medium (Not in list)"]),
            "the model selector uses listed Gemini variants and retains a saved effort missing from the catalog");
        var newPreference = ModelSelection.RememberRoute(restored, true, new("gemini-sample", "deep"), ready.Models);
        Check(newPreference.GeminiModelSlug == "gemini-sample-native-b" &&
            ModelSelection.Resolve(restored.With(true, newPreference), true, []) == ("gemini-sample-native-b", "deep") &&
            ModelSelection.Resolve(restored.With(true, new("gemini-sample")), true, ready.Models) == ("gemini-sample-native-a", "fast"),
            "Gemini sends the exact listed variant and persists its route when the catalog is unavailable");
        var automatic = ModelSelection.Picker(restored.With(true, new("gemini-future")), true, ready);
        Check(automatic.Reasoning.SequenceEqual([new ModelPickerOption(null, "Automatic")]) &&
            ModelSelection.Resolve(restored.With(true, new("gemini-future")), true, ready.Models) == ("gemini-future", null) &&
            ModelSelection.Resolve(chatSettings.With(true, new("gpt-future")), true, chatModels) == ("gpt-future", null),
            "models without advertised reasoning in either provider use Automatic");
        var missing = restored.With(false, new("gemini-removed"));
        Check(ModelSelection.Picker(missing, false, ready).Models.Last().Label.EndsWith("(Not in model list)", StringComparison.Ordinal) &&
            ModelSelection.Picker(missing, false, ready with { Status = ModelCatalogStatus.Cached }).Models.Last().Label == "gemini-removed" &&
            ModelSelection.Resolve(missing, false, ready.Models).Id == "gemini-removed", "only a fresh list marks a missing model and requests keep using it");

        var catalogPath = Path.Combine(directory, "catalogs");
        var catalog = new ModelCatalog("ChatGPT", catalogPath);
        using var cancellation = new CancellationTokenSource();
        var ct = cancellation.Token;
        string? account = "account-one";
        var requests = 0;
        Task<string?> Identify(CancellationToken _) => Task.FromResult<string?>(account);
        Task<AccountModelCatalog> Failing(CancellationToken _) => Task.FromException<AccountModelCatalog>(new HttpRequestException());
        await catalog.RefreshAsync(Identify, _ =>
        {
            requests++;
            return Task.FromResult(new AccountModelCatalog("account-one", chatModels));
        }, () => { }, ct);
        Check(catalog.Snapshot.Status == ModelCatalogStatus.Ready && requests == 1, "one refresh fetches a successful provider catalog once");
        var restarted = new ModelCatalog("ChatGPT", catalogPath);
        await restarted.RefreshAsync(Identify, Failing, () => { }, ct);
        Check(restarted.Snapshot.Status == ModelCatalogStatus.Cached && restarted.Snapshot.Models[0].Slug == "gpt-6.1-terra" &&
            restarted.Snapshot.Models[0].ReasoningOptions?.Select(option => option.Effort).SequenceEqual(["fast", "balanced"]) == true,
            "a failed refresh across a restart retains the same account's models and reasoning levels");
        account = "account-two";
        await restarted.RefreshAsync(Identify, Failing, () => { }, ct);
        Check(restarted.Snapshot.Status == ModelCatalogStatus.Unavailable && restarted.Snapshot.Models.Count == 0,
            "a different account never inherits the previous account's cached model list");
        await restarted.RefreshAsync(Identify, _ => Task.FromResult(new AccountModelCatalog("account-one", [new("gpt-6-luna", "Luna")])), () => { }, ct);
        Check(restarted.Snapshot.Status == ModelCatalogStatus.Unavailable && restarted.Snapshot.Models.Count == 0,
            "an account change during discovery cannot publish the wrong account's catalog");
        var fetching = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = new TaskCompletionSource<AccountModelCatalog>(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshing = restarted.RefreshAsync(Identify, _ => { fetching.SetResult(); return pending.Task; }, () => { }, ct);
        await fetching.Task;
        restarted.Disconnect(() => { });
        pending.SetResult(new("account-two", [new("gpt-6-luna", "Luna")]));
        await refreshing;
        Check(restarted.Snapshot.Status == ModelCatalogStatus.SignedOut && restarted.Snapshot.Models.Count == 0,
            "a late catalog response cannot repopulate the picker after sign-out");

        var store = new SecureStore(Path.Combine(directory, "model-test-connection"));
        var a = new SavedAccount { ClientId = "oaiapp_fixture", Subject = "model-fixture-subject", Email = "model-fixture@example.test",
            AccessToken = "synthetic-access", RefreshToken = "synthetic-refresh", Scopes = ["chatgpt.tokens.use.direct"], ExpiresAt = DateTimeOffset.UtcNow.AddHours(1) };
        store.Save(new SavedState { ActiveClientId = a.ClientId, Accounts = [a] });
        var handler = new RejectedModelHttp();
        using var connection = new ChatGptConnection(handler, store.DirectoryPath);
        using var language = new LanguageProvider(connection);
        language.Configure(chatSettings);
        language.UpdateModels("ChatGPT", chatModels);
        var sample = new LookupSample("will", "She lost the will to continue.");
        string? definitionError = null, translationError = null;
        try { await language.DefineAsync(sample, _ => { }, ct); }
        catch (ConnectionFailure failure) { definitionError = failure.Message; }
        try { await language.TranslateAsync(sample, ct); }
        catch (ConnectionFailure failure) { translationError = failure.Message; }
        Check(handler.Routes.SequenceEqual([("gpt-6.1-terra", "balanced"), ("gpt-6.2-sol", "deep")]) &&
            definitionError?.Contains("Word definition in Lexnip Settings", StringComparison.Ordinal) == true &&
            translationError?.Contains("Context translation in Lexnip Settings", StringComparison.Ordinal) == true,
            "each action sends its exact model and reasoning and a rejection points to Settings without fallback");
    }

    sealed class RejectedModelHttp : HttpMessageHandler
    {
        internal readonly List<(string?, string?)> Routes = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = document.RootElement;
            Routes.Add((root.GetProperty("model").GetString(), root.GetProperty("reasoning").GetProperty("effort").GetString()));
            return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"error\":{\"code\":\"model_not_found\"}}") };
        }
    }
}
