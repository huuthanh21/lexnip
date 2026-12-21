using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Lexnip.Connection;

// Direct, independent requests: no CLI, agent loop, tools or retained conversation.
public sealed partial class AntigravityConnection : IDisposable
{
    public const string FlashModel = "gemini-3.8-flash";
    internal const string LegacyFlashLow = FlashModel + "-low";
    public const string Model = FlashModel + "-tiered";
    internal const string DefaultReasoning = "low";
    internal static readonly AvailableModel TieredFlash = new(Model, "Gemini 3.8 Flash Tiered", DefaultReasoning,
        [new("low"), new("medium"), new("high")]);
    internal const string DefaultEndpoint = "https://daily-cloudcode-pa.googleapis.com";
    internal static readonly string[] Endpoints = [DefaultEndpoint, "https://daily-cloudcode-pa.sandbox.googleapis.com", "https://cloudcode-pa.googleapis.com"];
    readonly AntigravityStore store;
    readonly HttpClient http;
    readonly CancellationTokenSource lifetime = new();
    CancellationTokenSource signInLifetime = new();
    int signInGeneration;

    public AntigravityConnection() : this(new HttpClientHandler { AllowAutoRedirect = false }, null) { }
    internal AntigravityConnection(HttpMessageHandler handler, string? directory)
    {
        store = new(directory);
        http = new(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }
    public void Dispose() { lifetime.Cancel(); signInLifetime.Cancel(); http.Dispose(); }

    public async Task<AntigravityStatus> StatusAsync(CancellationToken ct = default)
    {
        using var lease = await store.LockAsync(ct);
        var account = store.Load();
        return new(account is { RefreshToken.Length: > 0 }, account?.Email, account?.ExpiresAt);
    }
    public async Task SignOutAsync(CancellationToken ct = default)
    {
        Interlocked.Increment(ref signInGeneration);
        signInLifetime.Cancel(); signInLifetime = new();
        using var lease = await store.LockAsync(ct);
        store.Clear();
    }
    public async Task WarmAsync(CancellationToken ct = default)
    {
        using var operation = Operation(ct);
        await CredentialsAsync(operation.Token).ConfigureAwait(false);
    }

    static string AccountKey(AntigravityAccount account) => CatalogIdentity.Key("google", !string.IsNullOrWhiteSpace(account.Email)
        ? "email\0" + account.Email.Trim().ToLowerInvariant() : "grant\0" + account.GrantId);

    public async Task<string?> ModelCatalogAccountAsync(CancellationToken ct = default)
    {
        using var lease = await store.LockAsync(ct).ConfigureAwait(false);
        var account = store.Load();
        if (account is null || string.IsNullOrWhiteSpace(account.RefreshToken)) return null;
        if (string.IsNullOrWhiteSpace(account.Email) && string.IsNullOrWhiteSpace(account.GrantId))
        {
            account = account with { GrantId = Guid.NewGuid().ToString("N") };
            store.Save(account);
        }
        return AccountKey(account);
    }

    public async Task<AccountModelCatalog> ModelCatalogAsync(CancellationToken ct = default)
    {
        using var operation = Operation(ct);
        try
        {
            var account = await CredentialsAsync(operation.Token).ConfigureAwait(false);
            using var request = ApiRequest(account.Endpoint, "fetchAvailableModels", account.AccessToken, new { });
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, operation.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) throw HttpFailure(response.StatusCode);
            if (response.Content.Headers.ContentLength > 1_000_000) throw Failure("invalid_model_catalog", "The account model catalog has an unexpected format.");
            using var stream = await response.Content.ReadAsStreamAsync(operation.Token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var bytes = new byte[8192]; int count;
            while ((count = await stream.ReadAsync(bytes, operation.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + count > 1_000_000) throw Failure("invalid_model_catalog", "The account model catalog has an unexpected format.");
                buffer.Write(bytes, 0, count);
            }
            using var document = JsonDocument.Parse(buffer.ToArray());
            if (!document.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Object)
                throw Failure("invalid_model_catalog", "The account model catalog has an unexpected format.");
            var available = new List<AvailableModel>();
            foreach (var entry in models.EnumerateObject())
            {
                var id = entry.Name;
                if (!id.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase) || entry.Value.ValueKind != JsonValueKind.Object ||
                    (entry.Value.TryGetProperty("isInternal", out var internalFlag) && internalFlag.ValueKind != JsonValueKind.False) ||
                    new[] { "image", "audio", "video", "embedding", "embed", "tts", "speech", "live", "robotics", "vision" }.Any(x => id.Contains(x, StringComparison.OrdinalIgnoreCase))) continue;
                if (available.Any(m => m.Slug == id)) continue;
                var name = entry.Value.TryGetProperty("displayName", out var display) && display.ValueKind == JsonValueKind.String ? display.GetString() : null;
                available.Add(new(id, name ?? id));
            }
            return new(AccountKey(account), GeminiModelDiscovery.Group(available));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && !lifetime.IsCancellationRequested)
        { throw Failure("antigravity_timeout", "Gemini timed out. Retry the request."); }
        catch (HttpRequestException) { throw Failure("antigravity_network", "Could not reach Antigravity. Check your connection and Retry."); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or IOException)
        { throw Failure("invalid_model_catalog", "The account model catalog has an unexpected format."); }
    }

    public async Task<InferenceResult> DefineAsync(LookupSample sample, Action<string>? delta = null, CancellationToken ct = default, string? model = null, string? reasoningEffort = null)
    {
        var result = await InferAsync(DefinitionFormat.Prompt(sample), DefinitionFormat.Source(sample), delta, ct, DefinitionFormat.Schema(gemini: true), 512, model, reasoningEffort).ConfigureAwait(false);
        return result with { Definition = DefinitionFormat.Parse(result.Text, sample.Word) };
    }
    public async Task<InferenceResult> TranslateAsync(LookupSample sample, CancellationToken ct = default, string? model = null, string? reasoningEffort = null)
    {
        var result = await InferAsync(TranslationPrompt.Instruction(sample), TranslationPrompt.Source(sample), null, ct, TranslationPrompt.Schema, 1024, model, reasoningEffort).ConfigureAwait(false);
        var translation = TranslationPrompt.Parse(result.Text);
        return result with { Text = translation.Text, TranslationHighlight = translation.Highlight };
    }

    async Task<InferenceResult> InferAsync(string instruction, string source, Action<string>? delta, CancellationToken ct, object responseSchema, int maxOutputTokens, string? model, string? reasoningEffort)
    {
        var wireModel = model ?? Model;
        if (wireModel == Model) reasoningEffort ??= DefaultReasoning;
        var timer = Stopwatch.StartNew();
        using var operation = Operation(ct);
        try
        {
            var account = await CredentialsAsync(operation.Token).ConfigureAwait(false);
            using var request = ApiRequest(account.Endpoint, "streamGenerateContent?alt=sse", account.AccessToken, BuildRequest(account.Project, instruction, source, responseSchema, maxOutputTokens, wireModel, reasoningEffort));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, operation.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) throw HttpFailure(response.StatusCode);
            using var stream = await response.Content.ReadAsStreamAsync(operation.Token).ConfigureAwait(false);
            var result = await ReadStreamAsync(stream, timer, delta, operation.Token).ConfigureAwait(false);
            return result with { Model = wireModel, ReasoningEffort = reasoningEffort };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && !lifetime.IsCancellationRequested)
        { throw Failure("antigravity_timeout", "Gemini timed out. Retry the request."); }
        catch (HttpRequestException) { throw Failure("antigravity_network", "Could not reach Antigravity. Check your connection and Retry."); }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or IOException)
        { throw Failure("antigravity_invalid_response", "Antigravity returned an unexpected response. Retry the request."); }
    }

    internal static object BuildRequest(string project, string instruction, string source, object responseSchema, int maxOutputTokens, string model, string? reasoningEffort)
    {
        var trajectory = Guid.NewGuid().ToString();
        // Tiered Flash counts reasoning against the output budget even when it hides thoughts.
        var generationConfig = new Dictionary<string, object> { ["maxOutputTokens"] = model == Model ? 8192 : maxOutputTokens, ["responseMimeType"] = "application/json", ["responseSchema"] = responseSchema };
        if (model == Model) generationConfig["thinkingConfig"] = new { includeThoughts = false, thinkingLevel = (reasoningEffort ?? DefaultReasoning).ToUpperInvariant() };
        else if (model == LegacyFlashLow) generationConfig["thinkingConfig"] = new { includeThoughts = false, thinkingBudget = 0 };
        return new
        {
            project, model, requestType = "agent", userAgent = "antigravity",
            requestId = $"agent/{Guid.NewGuid()}/{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}/{trajectory}/1",
            request = new
            {
                systemInstruction = new { role = "user", parts = new[] { new { text = instruction } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = source } } } },
                generationConfig,
                sessionId = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue).ToString(System.Globalization.CultureInfo.InvariantCulture),
                labels = new { last_step_index = "0", request_id = trajectory + "-0", trajectory_id = trajectory,
                    used_claude = "false", used_claude_conservative = "false", used_non_gemini_model = "false" }
            }
        };
    }
    internal static async Task<InferenceResult> ReadStreamAsync(Stream stream, Stopwatch timer, Action<string>? delta, CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var frame = new StringBuilder(); var output = new StringBuilder();
        double? first = null; bool finished = false;
        void Consume()
        {
            if (frame.Length == 0) return;
            if (frame.ToString() == "[DONE]") { frame.Clear(); return; }
            using var document = JsonDocument.Parse(frame.ToString()); frame.Clear();
            var root = document.RootElement;
            if (root.TryGetProperty("error", out _)) throw Failure("antigravity_stream_error", "Antigravity could not finish the response. Check your account and Retry.");
            if (root.TryGetProperty("response", out var wrapped)) root = wrapped;
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0) return;
            if (finished) throw Failure("antigravity_invalid_response", "Antigravity sent content after completion. Retry.");
            var candidate = candidates[0];
            if (candidate.TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("functionCall", out _)) throw Failure("antigravity_unexpected_tool", "Gemini returned a tool request instead of text. Retry.");
                    if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True) continue;
                    if (!part.TryGetProperty("text", out var text) || text.GetString() is not { Length: > 0 } chunk) continue;
                    if (output.Length + chunk.Length > 100_000) throw Failure("antigravity_invalid_response", "Gemini returned too much text. Retry.");
                    first ??= timer.Elapsed.TotalMilliseconds; output.Append(chunk); delta?.Invoke(chunk);
                }
            if (candidate.TryGetProperty("finishReason", out var reason))
            {
                if (reason.GetString() != "STOP") throw Failure("antigravity_incomplete", "Gemini did not complete the response. Retry.");
                finished = true;
            }
        }
        while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            if (line.Length > 1_000_000) throw Failure("antigravity_invalid_response", "Antigravity returned an oversized frame. Retry.");
            if (line.Length == 0) { Consume(); continue; }
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
            if (frame.Length + line.Length > 1_000_000) throw Failure("antigravity_invalid_response", "Antigravity returned an oversized frame. Retry.");
            if (frame.Length > 0) frame.Append('\n');
            frame.Append(line.AsSpan(5).TrimStart());
        }
        Consume();
        if (!finished || output.Length == 0) throw Failure("antigravity_incomplete", "Gemini returned no complete response. Retry.");
        return new(output.ToString().Trim(), first ?? timer.Elapsed.TotalMilliseconds, timer.Elapsed.TotalMilliseconds, null);
    }
    CancellationTokenSource Operation(CancellationToken ct)
    {
        var operation = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.Token);
        operation.CancelAfter(TimeSpan.FromSeconds(60)); return operation;
    }
    static HttpRequestMessage ApiRequest(string endpoint, string method, string access, object body)
    {
        if (!Endpoints.Contains(endpoint)) throw Failure("antigravity_invalid_endpoint", "Reconnect Antigravity in Settings.");
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint + "/v1internal:" + method);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        // Protocol compatibility header from pi-antigravity; this is an unofficial Lexnip integration.
        request.Headers.TryAddWithoutValidation("User-Agent", "antigravity/cli/1.2.4 (aidev_client; os_type=linux; arch=amd64; cl=982146307; auth_method=consumer)");
        request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return request;
    }
    internal static ConnectionFailure Failure(string code, string text) => new("connection", code, text);
    static ConnectionFailure HttpFailure(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => Failure("antigravity_auth", "Reconnect Antigravity in Settings, then Retry."),
        HttpStatusCode.Forbidden => Failure("antigravity_permission", "Antigravity access was denied. Check account verification and model access in Antigravity, then Retry."),
        HttpStatusCode.TooManyRequests => new("limit", "antigravity_quota", "Antigravity usage is limited. Wait for your account allowance to reset, then Retry."),
        _ => new ConnectionFailure("inference", "antigravity_request_failed", "Antigravity could not complete the request. Retry.", (int)status)
    };
}
