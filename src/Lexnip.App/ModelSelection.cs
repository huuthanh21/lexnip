using Lexnip.Connection;

namespace Lexnip.App;

internal sealed record ModelPreference(string? Model = null, string? Reasoning = null, string? GeminiModelSlug = null);
internal sealed record ModelPickerOption(string? Value, string Label);
internal sealed record ModelPickerState(ModelPreference Preference, IReadOnlyList<ModelPickerOption> Models,
    IReadOnlyList<ModelPickerOption> Reasoning, string? Status);

internal static class ModelSelection
{
    const string Flash = AntigravityConnection.FlashModel;
    static string DefaultModel(string provider, bool translation) => provider == "Antigravity" ? Flash :
        translation ? "gpt-6.1-sol" : "gpt-6-luna";
    static string KnownName(string id) => id switch
    {
        Flash => "Gemini 3.8 Flash Low",
        "gpt-6-luna" => "GPT-6-Luna",
        "gpt-6.1-sol" => "GPT-6.1-Sol",
        _ => id
    };
    static string EffortName(string effort) => char.ToUpperInvariant(effort[0]) + effort[1..].Replace('_', ' ');
    static string? Configured(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
    static string? DefaultReasoning(string provider, AvailableModel? model)
    {
        if (provider == "Antigravity" && model is not null)
        {
            var slug = model.Slug == Flash ? AntigravityConnection.Model : model.DefaultModelSlug;
            return model.ReasoningOptions?.FirstOrDefault(option => option.ModelSlug == slug)?.Effort;
        }
        return model?.DefaultReasoning is { Length: > 0 } declared &&
            model.ReasoningOptions?.Any(option => option.Effort == declared) == true ? declared : null;
    }

    internal static (string Id, string? Effort) Resolve(ProviderChoice settings, bool translation, IReadOnlyList<AvailableModel> models)
    {
        var preference = settings.Get(translation);
        var id = Configured(preference.Model) ?? DefaultModel(settings.Provider, translation);
        var model = models.FirstOrDefault(entry => entry.Slug == id);
        var requested = Configured(preference.Reasoning);
        var effort = requested ?? DefaultReasoning(settings.Provider, model);
        if (settings.Provider != "Antigravity") return (id, effort);

        if (requested is not null)
        {
            var variant = model?.ReasoningOptions?.FirstOrDefault(option => option.Effort == requested)?.ModelSlug;
            // Older settings stored the Flash effort separately, before they stored its exact model ID.
            var legacyVariant = id == Flash && requested.All(char.IsAsciiLetterOrDigit) ? $"{Flash}-{requested}" : null;
            return (variant ?? preference.GeminiModelSlug ?? legacyVariant ?? id, effort);
        }
        if (id == Flash) return (AntigravityConnection.Model, effort);
        return (model?.DefaultModelSlug ?? preference.GeminiModelSlug ?? id, effort);
    }

    internal static ModelPreference RememberRoute(ProviderChoice settings, bool translation, ModelPreference preference,
        IReadOnlyList<AvailableModel> models)
    {
        if (settings.Provider != "Antigravity" || (preference.Model is null && preference.Reasoning is null))
            return preference with { GeminiModelSlug = null };
        var route = Resolve(settings.With(translation, preference), translation, models);
        return preference with { GeminiModelSlug = route.Id };
    }

    internal static ModelPickerState Picker(ProviderChoice settings, bool translation, ModelCatalogSnapshot catalog)
    {
        var preference = settings.Get(translation);
        var saved = Configured(preference.Model);
        var requested = Configured(preference.Reasoning);
        preference = preference with { Model = saved, Reasoning = requested };
        var defaultModel = DefaultModel(settings.Provider, translation);
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var model in catalog.Models)
            labels.TryAdd(model.Slug, Configured(model.DisplayName) ?? KnownName(model.Slug));

        var modelOptions = new List<ModelPickerOption> { new(null, $"{labels.GetValueOrDefault(defaultModel) ?? KnownName(defaultModel)} (Default)") };
        foreach (var (id, label) in labels)
        {
            var representsDefault = id == defaultModel || (settings.Provider == "Antigravity" && id == AntigravityConnection.Model);
            if (!representsDefault || saved == id) modelOptions.Add(new(id, label));
        }
        if (saved is not null && !modelOptions.Any(option => option.Value == saved))
        {
            var suffix = catalog.Status == ModelCatalogStatus.Ready && saved != defaultModel ? " (Not in model list)" : "";
            modelOptions.Add(new(saved, KnownName(saved) + suffix));
        }

        var selected = catalog.Models.FirstOrDefault(entry => entry.Slug == (saved ?? defaultModel));
        var options = selected?.ReasoningOptions;
        var defaultEffort = DefaultReasoning(settings.Provider, selected);
        var reasoningOptions = new List<ModelPickerOption> { new(null, defaultEffort is null ? "Automatic" : $"{EffortName(defaultEffort)} (Default)") };
        foreach (var option in options ?? [])
        {
            var effort = option.Effort;
            if (string.IsNullOrWhiteSpace(effort) || (effort == defaultEffort && requested != effort) ||
                reasoningOptions.Any(item => item.Value == effort)) continue;
            reasoningOptions.Add(new(effort, EffortName(effort)));
        }
        if (requested is not null && !reasoningOptions.Any(option => option.Value == requested))
        {
            var suffix = catalog.Status == ModelCatalogStatus.Ready && options is { Count: > 0 } ? " (Not in list)" : "";
            reasoningOptions.Add(new(requested, EffortName(requested) + suffix));
        }
        return new(preference, modelOptions, reasoningOptions, catalog.Status switch
        {
            ModelCatalogStatus.Loading => "Checking available models…",
            ModelCatalogStatus.SignedOut => "Sign in under Accounts to see available models.",
            ModelCatalogStatus.Cached => "Could not refresh models. Showing the last model list for this account.",
            ModelCatalogStatus.Unavailable => "Could not load the model list. Reconnect under Accounts or restart Lexnip to try again.",
            _ => null
        });
    }
}
