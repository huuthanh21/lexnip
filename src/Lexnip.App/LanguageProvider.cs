using System.Text.Json;
using Lexnip.Connection;

namespace Lexnip.App;

internal sealed record ProviderChoice(string Provider = "Antigravity", ModelPreference? GeminiDefinition = null,
    ModelPreference? GeminiTranslation = null, ModelPreference? ChatGptDefinition = null, ModelPreference? ChatGptTranslation = null,
    string TranslationLanguage = "vi")
{
    internal ModelPreference Get(bool translation) => (Provider == "Antigravity"
        ? translation ? GeminiTranslation : GeminiDefinition
        : translation ? ChatGptTranslation : ChatGptDefinition) ?? new();

    internal ProviderChoice With(bool translation, ModelPreference preference)
    {
        var value = preference == new ModelPreference() ? null : preference;
        return (Provider, translation) switch
        {
            ("Antigravity", false) => this with { GeminiDefinition = value },
            ("Antigravity", true) => this with { GeminiTranslation = value },
            (_, false) => this with { ChatGptDefinition = value },
            _ => this with { ChatGptTranslation = value }
        };
    }
}

internal sealed class ProviderSettings(string? path = null)
{
    readonly string path = path ?? Path.Combine(AppProfile.DataDirectory, "provider.json");
    internal ProviderChoice Load()
    {
        try
        {
            if (!File.Exists(path)) return new();
            var value = JsonSerializer.Deserialize<ProviderChoice>(File.ReadAllText(path));
            return value?.Provider is "Antigravity" or "ChatGPT"
                ? value with { TranslationLanguage = TranslationLanguages.Resolve(value.TranslationLanguage).Name }
                : new();
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException) { return new(); }
    }
    internal void Save(ProviderChoice value)
    {
        if (value.Provider is not ("Antigravity" or "ChatGPT")) throw new ArgumentException("Choose Gemini or ChatGPT.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(value)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

// Account connections outlive provider selection. The controller dismisses before switching.
internal sealed class LanguageProvider(ChatGptConnection chatGpt, AntigravityCli? gemini = null) : IDefinitionProvider, ITranslationProvider, IDisposable
{
    readonly AntigravityCli antigravity = gemini ?? new(AppProfile.DataDirectory);
    ProviderChoice choice = new();
    IReadOnlyList<AvailableModel> geminiModels = [], chatGptModels = [];
    internal void Configure(ProviderChoice value) => Volatile.Write(ref choice, value);
    internal void UpdateModels(string provider, IReadOnlyList<AvailableModel> models)
    {
        if (provider == "Antigravity") Volatile.Write(ref geminiModels, models);
        else Volatile.Write(ref chatGptModels, models);
    }

    public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct) =>
        RequestAsync(false, (gemini, model, effort) => gemini
            ? antigravity.DefineAsync(sample, delta, ct, model: model, reasoningEffort: effort)
            : chatGpt.DefineAsync(sample, delta, ct, model: model, reasoningEffort: effort));

    public Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct) =>
        RequestAsync(true, (gemini, model, effort) => gemini
            ? antigravity.TranslateAsync(sample, ct, model: model, reasoningEffort: effort)
            : chatGpt.TranslateAsync(sample, ct: ct, model: model, reasoningEffort: effort));

    async Task<InferenceResult> RequestAsync(bool translation, Func<bool, string, string?, Task<InferenceResult>> send)
    {
        var settings = Volatile.Read(ref choice);
        var gemini = settings.Provider == "Antigravity";
        var model = ModelSelection.Resolve(settings, translation, gemini ? Volatile.Read(ref geminiModels) : Volatile.Read(ref chatGptModels));
        try { return await send(gemini, model.Id, model.Effort).ConfigureAwait(false); }
        catch (ConnectionFailure failure) when (failure.Code is "model_not_available" or "model_not_found" or
            "unsupported_model" or "unsupported_reasoning_effort" || failure.Category == "inference" && failure.Status is 400 or 404 or 422 ||
            settings.Get(translation) != new ModelPreference() && (failure.Status == 403 || failure.Code is "antigravity_permission" or "antigravity_stream_error"))
        {
            var action = translation ? "Context translation" : "Word definition";
            throw new ConnectionFailure(failure.Category, failure.Code,
                $"The provider rejected this request. Check the model and reasoning for {action} in Lexnip Settings.",
                failure.Status, failure.RequestId, failure.BodyShape);
        }
    }

    internal Task WarmAsync(CancellationToken ct) => Volatile.Read(ref choice).Provider == "Antigravity" ? antigravity.WarmAsync(ct) : Task.CompletedTask;
    internal Task<string?> ModelCatalogAccountAsync(string provider, CancellationToken ct) => provider == "Antigravity"
        ? antigravity.ModelCatalogAccountAsync(ct) : chatGpt.ModelCatalogAccountAsync(ct);
    internal Task<AccountModelCatalog> ModelCatalogAsync(string provider, CancellationToken ct) => provider == "Antigravity"
        ? antigravity.ModelCatalogAsync(ct) : chatGpt.ModelCatalogAsync(ct);
    internal Task<AntigravityStatus> StatusAsync(CancellationToken ct) => antigravity.StatusAsync(ct);
    internal Task SignInAsync(CancellationToken ct) => antigravity.SignInAsync(ct);
    internal Task SignOutAsync(CancellationToken ct) => antigravity.SignOutAsync(ct);
    public void Dispose() => antigravity.Dispose();
}
