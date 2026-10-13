using System.Text.Json;
using Lexnip.Connection;

namespace Lexnip.App;

internal sealed record ProviderChoice(string Provider = "Antigravity");

internal sealed class ProviderSettings(string? path = null)
{
    readonly string path = path ?? Path.Combine(AppProfile.DataDirectory, "provider.json");
    internal ProviderChoice Load()
    {
        try
        {
            if (!File.Exists(path)) return new();
            var value = JsonSerializer.Deserialize<ProviderChoice>(File.ReadAllText(path));
            return value?.Provider is "Antigravity" or "ChatGPT" ? value : new();
        }
        catch (JsonException) { return new(); }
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
internal sealed class LanguageProvider(ChatGptConnection chatGpt, AntigravityConnection? gemini = null) : IDefinitionProvider, ITranslationProvider, IDisposable
{
    readonly AntigravityConnection antigravity = gemini ?? new();
    bool useGemini;
    internal void Configure(ProviderChoice choice) => Volatile.Write(ref useGemini, choice.Provider == "Antigravity");
    public Task<InferenceResult> DefineAsync(LookupSample sample, Action<string> delta, CancellationToken ct)
    {
        return Volatile.Read(ref useGemini) ? antigravity.DefineAsync(sample, delta, ct) : chatGpt.DefineAsync(sample, delta, ct, model: "gpt-6-luna", reasoningEffort: "none");
    }
    public Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct)
    {
        return Volatile.Read(ref useGemini) ? antigravity.TranslateAsync(sample, ct) : chatGpt.TranslateAsync(sample, ct: ct, model: "gpt-6.1-sol", reasoningEffort: "low");
    }
    internal Task WarmAsync(CancellationToken ct) => Volatile.Read(ref useGemini) ? antigravity.WarmAsync(ct) : Task.CompletedTask;
    internal Task<AntigravityStatus> StatusAsync(CancellationToken ct) => antigravity.StatusAsync(ct);
    internal Task SignInAsync(CancellationToken ct) => antigravity.SignInAsync(ct);
    internal Task SignOutAsync(CancellationToken ct) => antigravity.SignOutAsync(ct);
    public void Dispose() => antigravity.Dispose();
}
