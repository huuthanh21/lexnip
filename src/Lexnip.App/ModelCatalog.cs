using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lexnip.Connection;

namespace Lexnip.App;

internal enum ModelCatalogStatus { Idle, Loading, SignedOut, Ready, Cached, Unavailable }
internal sealed record ModelCatalogSnapshot(IReadOnlyList<AvailableModel> Models, ModelCatalogStatus Status);

// One instance per provider. Refresh and disconnect run on the Settings thread.
internal sealed class ModelCatalog(string provider, string? directory = null)
{
    long revision;
    AccountModelCatalog? lastSuccessful;
    internal ModelCatalogSnapshot Snapshot { get; private set; } = new([], ModelCatalogStatus.Idle);

    internal void Disconnect(Action changed)
    {
        revision++;
        Publish([], ModelCatalogStatus.SignedOut, changed);
    }

    internal async Task RefreshAsync(Func<CancellationToken, Task<string?>> identify,
        Func<CancellationToken, Task<AccountModelCatalog>> fetch, Action changed, CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return;
        var request = ++revision;
        bool Current() => revision == request && !ct.IsCancellationRequested;
        Publish([], ModelCatalogStatus.Loading, changed);
        await Task.Yield();
        if (!Current()) return;
        string? account = null;
        IReadOnlyList<AvailableModel>? cached = null;
        try
        {
            account = await identify(ct);
            if (!Current()) return;
            if (account is null) { Publish([], ModelCatalogStatus.SignedOut, changed); return; }
            cached = lastSuccessful is { } previous && previous.AccountKey == account ? previous.Models : Load(account);
            if (cached is not null) Publish(cached, ModelCatalogStatus.Loading, changed);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var result = await fetch(timeout.Token);
            if (!Current()) return;
            var active = await identify(ct);
            if (!Current()) return;
            if (active is null) { Publish([], ModelCatalogStatus.SignedOut, changed); return; }
            if (result.AccountKey != account || active != account)
            {
                Publish([], ModelCatalogStatus.Unavailable, changed);
                return;
            }
            lastSuccessful = result;
            Save(account, result.Models);
            Publish(result.Models, ModelCatalogStatus.Ready, changed);
        }
        catch (Exception) when (!Current()) { }
        catch (Exception)
        {
            if (account is not null)
            {
                try
                {
                    var active = await identify(ct);
                    if (!Current()) return;
                    if (active is null) { Publish([], ModelCatalogStatus.SignedOut, changed); return; }
                    if (active != account) cached = null;
                }
                catch (Exception) { cached = null; }
            }
            if (Current()) Publish(cached ?? [], cached is null ? ModelCatalogStatus.Unavailable : ModelCatalogStatus.Cached, changed);
        }
    }

    void Publish(IReadOnlyList<AvailableModel> models, ModelCatalogStatus status, Action changed)
    {
        Snapshot = new(models, status);
        changed();
    }

    string CachePath(string account) => Path.Combine(directory ?? Path.Combine(AppProfile.DataDirectory, "model-catalogs"),
        provider + "-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account))) + ".json");

    AvailableModel[]? Load(string account)
    {
        try
        {
            var path = CachePath(account);
            if (!File.Exists(path) || new FileInfo(path).Length > 1_048_576) return null;
            var models = JsonSerializer.Deserialize<AvailableModel[]>(File.ReadAllText(path));
            return models is not null && models.All(model => model is { Slug.Length: > 0, DisplayName: not null } &&
                model.ReasoningOptions?.Any(option => option is not { Effort.Length: > 0 }) != true) ? models : null;
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    void Save(string account, IReadOnlyList<AvailableModel> models)
    {
        var path = CachePath(account);
        var temporary = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(models));
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
