using System.Text.Json;

namespace Lexnip.Connection;

internal static class ChatGptReasoningCatalog
{
    internal const string Url = "https://raw.githubusercontent.com/openai/codex/main/codex-rs/models-manager/models.json";
    private const int MaxBytes = 4_000_000;

    internal static AvailableModel ParseModel(JsonElement model, bool codex = false)
    {
        var slug = ProviderProtocol.String(model, "slug");
        var displayName = ProviderProtocol.String(model, "display_name");
        IReadOnlyList<ModelReasoningOption>? options = null;
        if (model.TryGetProperty("supported_reasoning_levels", out var levels) && levels.ValueKind == JsonValueKind.Array)
        {
            var parsed = new List<ModelReasoningOption>();
            foreach (var level in levels.EnumerateArray())
            {
                if (level.ValueKind != JsonValueKind.Object) continue;
                var effort = ProviderProtocol.String(level, "effort");
                // Codex ultra invokes its own multi-agent workflow, not a plain Responses effort.
                if (string.IsNullOrWhiteSpace(effort) || (codex && effort == "ultra")) continue;
                if (!parsed.Any(o => o.Effort == effort)) parsed.Add(new ModelReasoningOption(effort));
            }
            if (parsed.Count > 0) options = parsed;
        }
        var defaultEffort = ProviderProtocol.String(model, "default_reasoning_level");
        if (options is null || !options.Any(o => o.Effort == defaultEffort)) defaultEffort = "";
        return new AvailableModel(slug, displayName, defaultEffort.Length == 0 ? null : defaultEffort, options);
    }

    internal static AvailableModel Supplement(AvailableModel model, IReadOnlyDictionary<string, AvailableModel> supplement)
    {
        if (!supplement.TryGetValue(model.Slug, out var fallback)) return model;
        var options = model.ReasoningOptions ?? fallback.ReasoningOptions;
        var defaultEffort = model.DefaultReasoning;
        if (defaultEffort is null && options is not null && options.Any(o => o.Effort == fallback.DefaultReasoning))
            defaultEffort = fallback.DefaultReasoning;
        return model with { ReasoningOptions = options, DefaultReasoning = defaultEffort };
    }

    internal static async Task<IReadOnlyDictionary<string, AvailableModel>> LoadAsync(HttpClient http, CancellationToken ct)
    {
        var result = new Dictionary<string, AvailableModel>(StringComparer.Ordinal);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Url);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes) return result;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var bytes = new byte[8192];
            int count;
            while ((count = await stream.ReadAsync(bytes, timeout.Token).ConfigureAwait(false)) != 0)
            {
                if (buffer.Length + count > MaxBytes) return result;
                buffer.Write(bytes, 0, count);
            }
            buffer.Position = 0;
            using var document = await JsonDocument.ParseAsync(buffer, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array) return result;
            foreach (var entry in models.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) continue;
                var model = ParseModel(entry, codex: true);
                if (model.Slug.Length > 0) result.TryAdd(model.Slug, model);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or InvalidOperationException) { }
        return result;
    }
}
