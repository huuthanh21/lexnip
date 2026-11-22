namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    readonly ModelCatalog geminiModels = new("Antigravity");
    readonly ModelCatalog chatGptModels = new("ChatGPT");
    bool modelDiscoveryStarted;

    ModelCatalog Catalog(string provider) => provider == "Antigravity" ? geminiModels : chatGptModels;

    void StartModelDiscovery()
    {
        if (modelDiscoveryStarted || AccountChangesDisabled) return;
        modelDiscoveryStarted = true;
        RefreshModelCatalog("Antigravity");
        RefreshModelCatalog("ChatGPT");
    }

    void RefreshModelCatalog(string provider)
    {
        if (quitting || AccountChangesDisabled || languageProvider is not { } language) return;
        _ = Catalog(provider).RefreshAsync(ct => language.ModelCatalogAccountAsync(provider, ct),
            ct => language.ModelCatalogAsync(provider, ct), () => ModelCatalogChanged(provider), settingsLifetime.Token);
    }

    void ModelCatalogChanged(string provider)
    {
        languageProvider?.UpdateModels(provider, Catalog(provider).Snapshot.Models);
        if (providerChoice.Provider == provider) RenderModelSettings();
    }

    ModelPickerState GetModelPickerState(bool translation) =>
        ModelSelection.Picker(providerChoice, translation, Catalog(providerChoice.Provider).Snapshot);

    bool TrySaveModelPreference(bool translation, ModelPreference preference)
    {
        var models = Catalog(providerChoice.Provider).Snapshot.Models;
        var next = providerChoice.With(translation, ModelSelection.RememberRoute(providerChoice, translation, preference, models));
        if (next == providerChoice) return true;
        try { providerSettings.Save(next); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            providerFeedback.Message = "Could not save the model settings. Try again.";
            providerFeedback.IsOpen = true;
            return false;
        }
        providerChoice = next;
        languageProvider!.Configure(next);
        providerFeedback.IsOpen = false;
        return true;
    }
}
