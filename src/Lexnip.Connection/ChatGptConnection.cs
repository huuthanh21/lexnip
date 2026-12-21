using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Lexnip.Connection;

public sealed class ChatGptConnection : IDisposable
{
    private const string TokenEndpoint = "https://auth.openai.com/api/accounts/oauth/token";
    private readonly SecureStore store;
    private readonly HttpClient http;
    private readonly IdentityValidator validator = new();
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource signInLifetime = new();
    private int signInGeneration;
    public static string CredentialDirectory => SecureStore.DefaultDirectory;

    public ChatGptConnection() : this(new HttpClientHandler { AllowAutoRedirect = false }, null) { }
    internal ChatGptConnection(HttpMessageHandler handler, string? directory, string[]? legacyDirectories = null)
    {
        store = new SecureStore(directory, legacyDirectories);
        http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };
    }
    public void Dispose() { lifetime.Cancel(); signInLifetime.Cancel(); http.Dispose(); }

    public async Task SignOutAsync(CancellationToken ct = default)
    {
        Interlocked.Increment(ref signInGeneration);
        signInLifetime.Cancel();
        signInLifetime = new();
        using var lease = await store.LockAsync(ct);
        var state = store.Load();
        state.PendingClientId = null;
        foreach (var account in state.Accounts)
        {
            account.AccessToken = account.RefreshToken = account.IdToken = "";
            account.Scopes = []; account.ExpiresAt = DateTimeOffset.MinValue; account.EarliestRefreshAt = null;
        }
        // Keep host/client/subject registration and chosen model for returning official consent.
        store.Save(state);
    }

    public async Task<ConnectionStatus> StatusAsync(CancellationToken ct = default)
    {
        using var lease = await store.LockAsync(ct);
        var state = store.Load(); store.Save(state);
        return new(state.HostId, state.ActiveClientId, state.Accounts.Select(a => new AccountStatus(
            a.ClientId, a.Email, a.PlanEnabled, a.RefreshToken.Length > 0,
            a.ExpiresAt, a.EarliestRefreshAt, a.Model, a.ModelEffort)).ToArray());
    }

    public async Task SelectAccountAsync(string clientId, CancellationToken ct = default)
    {
        using var lease = await store.LockAsync(ct);
        var state = store.Load();
        if (!state.Accounts.Any(a => a.ClientId == clientId)) throw new ConnectionFailure("connection", "unknown_account", "Select a saved ChatGPT account.");
        state.ActiveClientId = clientId; store.Save(state);
    }

    public async Task SignInAsync(bool newAccount = false, CancellationToken ct = default)
    {
        var generation = Volatile.Read(ref signInGeneration);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.Token, signInLifetime.Token);
        ct = operation.Token;
        SavedState initial;
        using (var lease = await store.LockAsync(ct)) { initial = store.Load(); store.Save(initial); }
        var previous = newAccount ? null : initial.Accounts.FirstOrDefault(a => a.ClientId == initial.ActiveClientId);
        if (!newAccount && previous is null && initial.PendingClientId is not null)
            previous = new SavedAccount { ClientId = initial.PendingClientId };
        using var listener = StartListener(out var callbackUri);
        var attempt = new OAuthAttempt(initial.HostId, callbackUri, previous);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(10));
        // Never print authorization URLs, which may contain a returning account's ID token hint.
        Process.Start(new ProcessStartInfo(attempt.AuthorizationUrl()) { UseShellExecute = true });
        while (true)
        {
            var context = await listener.GetContextAsync().WaitAsync(deadline.Token);
            if (context.Request.Url?.AbsolutePath != "/auth/callback" || context.Request.HttpMethod != "GET")
            { context.Response.StatusCode = 404; context.Response.Close(); continue; }
            try
            {
                var callback = attempt.AcceptCallback(OAuthAttempt.ParseQuery(context.Request.Url.Query));
                if (previous is null || previous.Subject.Length == 0)
                {
                    using var lease = await store.LockAsync(ct);
                    var current = store.Load(); current.PendingClientId = callback.ClientId; store.Save(current);
                }
                var fields = new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code", ["client_id"] = callback.ClientId,
                    ["code"] = callback.Code, ["code_verifier"] = attempt.Verifier,
                    ["redirect_uri"] = attempt.RedirectUri, ["resource"] = "https://api.openai.com/v1"
                };
                using var tokens = await PostTokensAsync(fields, false, deadline.Token);
                var account = await BuildAccountAsync(tokens.RootElement, callback.ClientId, attempt.Nonce,
                    previous?.Subject.Length > 0 ? previous : null, deadline.Token);
                using (var lease = await store.LockAsync(ct))
                {
                    var current = store.Load();
                    ct.ThrowIfCancellationRequested();
                    if (generation != Volatile.Read(ref signInGeneration)) throw new OperationCanceledException(ct);
                    current.Accounts.RemoveAll(a => a.ClientId == account.ClientId);
                    current.Accounts.Add(account); current.ActiveClientId = account.ClientId;
                    current.PendingClientId = null; store.Save(current);
                }
                await CallbackPageAsync(context.Response, "Lexnip is connected. You can close this tab and return to the Lexnip check window.");
                return;
            }
            catch (ConnectionFailure failure) when (failure.Code is "state_mismatch" or "duplicate_callback_field")
            { await CallbackPageAsync(context.Response, "Unexpected callback rejected. The original sign-in attempt is still waiting.", 400); }
            catch
            { await CallbackPageAsync(context.Response, "Lexnip could not complete sign-in. Return to its check window for the reason.", 400); throw; }
        }
    }

    private static HttpListener StartListener(out string uri)
    {
        for (var attempt = 0; ; attempt++)
        {
            var probe = new TcpListener(IPAddress.Loopback, 0); probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            var listener = new HttpListener(); listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            try { listener.Start(); uri = $"http://127.0.0.1:{port}/auth/callback"; return listener; }
            catch (HttpListenerException) when (attempt < 10) { listener.Close(); }
        }
    }

    private static async Task CallbackPageAsync(HttpListenerResponse response, string text, int status = 200)
    {
        response.StatusCode = status; response.ContentType = "text/html; charset=utf-8";
        response.Headers["Cache-Control"] = "no-store";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        var bytes = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Lexnip</title><h1>Lexnip</h1><p>" + WebUtility.HtmlEncode(text) + "</p>");
        response.ContentLength64 = bytes.Length;
        try { await response.OutputStream.WriteAsync(bytes); }
        finally { response.Close(); }
    }

    private async Task<JsonDocument> PostTokensAsync(Dictionary<string, string> fields, bool refresh, CancellationToken ct)
    {
        using var response = await http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(fields), ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw ProviderProtocol.Failure((int)response.StatusCode, body, RequestId(response), refresh);
        return JsonDocument.Parse(body);
    }

    private async Task<SavedAccount> BuildAccountAsync(JsonElement tokens, string clientId, string? nonce,
        SavedAccount? previous, CancellationToken ct)
    {
        var idToken = ProviderProtocol.String(tokens, "id_token");
        var access = ProviderProtocol.String(tokens, "access_token");
        var refresh = ProviderProtocol.String(tokens, "refresh_token");
        var type = ProviderProtocol.String(tokens, "token_type");
        if (access.Length == 0 || !type.Equals("Bearer", StringComparison.OrdinalIgnoreCase) ||
            (previous is null && idToken.Length == 0) || (previous is not null && refresh.Length == 0))
            throw new ConnectionFailure("connection", "invalid_token_response", "OpenAI returned incomplete credentials; the previous connection is preserved.");
        (string Subject, string Email) identity;
        try
        {
            identity = idToken.Length > 0
                ? await validator.ValidateAsync(idToken, clientId, nonce, previous?.Subject, ct)
                : (previous!.Subject, previous.Email);
        }
        catch (SecurityTokenException)
        { throw new ConnectionFailure("permission", "invalid_identity", "OpenAI's signed identity could not be validated. The previous account remains unchanged."); }
        if (!tokens.TryGetProperty("expires_in", out var expiry) || !expiry.TryGetInt64(out var seconds) || seconds <= 0)
            throw new ConnectionFailure("connection", "invalid_expiry", "OpenAI returned no valid token expiration.");
        DateTimeOffset? earliest = null;
        if (tokens.TryGetProperty("earliest_refresh_at", out var earliestValue) && earliestValue.ValueKind != JsonValueKind.Null)
        {
            if (earliestValue.ValueKind == JsonValueKind.Number) earliest = DateTimeOffset.FromUnixTimeSeconds(earliestValue.GetInt64());
            else if (DateTimeOffset.TryParse(earliestValue.GetString(), out var parsed)) earliest = parsed;
            else throw new ConnectionFailure("connection", "invalid_renewal_time", "OpenAI returned an unrecognized renewal time.");
        }
        return new SavedAccount
        {
            ClientId = clientId, Subject = identity.Subject, Email = identity.Email,
            AccessToken = access, RefreshToken = refresh, IdToken = idToken.Length > 0 ? idToken : previous?.IdToken ?? "",
            Scopes = tokens.TryGetProperty("scope", out _) ? ProviderProtocol.String(tokens, "scope").Split(' ', StringSplitOptions.RemoveEmptyEntries) :
                previous?.Scopes ?? [], ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(seconds), EarliestRefreshAt = earliest,
            Model = previous?.Model, ModelEffort = previous?.ModelEffort
        };
    }

    public async Task<RenewalResult> RenewAsync(bool force = false, CancellationToken ct = default)
    {
        using var lease = await store.LockAsync(ct);
        var state = store.Load(); var account = Active(state);
        return await RenewLockedAsync(state, account, force, ct);
    }

    private async Task<RenewalResult> RenewLockedAsync(SavedState state, SavedAccount account, bool force, CancellationToken ct)
    {
        if ((!force && account.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2)) ||
            account.EarliestRefreshAt > DateTimeOffset.UtcNow)
            return new(false, account.ExpiresAt, account.EarliestRefreshAt);
        if (account.RefreshToken.Length == 0) throw new ConnectionFailure("connection", "no_renewable_session", "Continue with ChatGPT to establish renewable access.");
        try
        {
            using var tokens = await PostTokensAsync(new()
            {
                ["grant_type"] = "refresh_token", ["client_id"] = account.ClientId,
                ["refresh_token"] = account.RefreshToken, ["resource"] = "https://api.openai.com/v1"
            }, true, ct);
            var replacement = await BuildAccountAsync(tokens.RootElement, account.ClientId, null, account, ct);
            state.Accounts[state.Accounts.IndexOf(account)] = replacement; store.Save(state);
            return new(true, replacement.ExpiresAt, replacement.EarliestRefreshAt);
        }
        catch (ConnectionFailure failure) when (failure.Code is "invalid_grant" or "invalid_refresh_token" or
            "token_expired" or "refresh_token_expired" or "refresh_token_invalidated" or "refresh_token_reused")
        {
            account.AccessToken = account.RefreshToken = account.IdToken = "";
            account.Scopes = []; store.Save(state); throw;
        }
    }

    private static SavedAccount Active(SavedState state) => state.Accounts.FirstOrDefault(a => a.ClientId == state.ActiveClientId)
        ?? throw new ConnectionFailure("connection", "not_connected", "Continue with ChatGPT first.");

    private async Task<SavedAccount> CredentialsAsync(CancellationToken ct)
    {
        using var lease = await store.LockAsync(ct);
        var state = store.Load(); var account = Active(state);
        await RenewLockedAsync(state, account, false, ct);
        account = Active(state);
        if (!account.PlanEnabled) throw new ConnectionFailure("permission", "plan_scope_missing", "Sign-in succeeded, but ChatGPT plan usage was not granted. Enable it through Continue with ChatGPT.");
        if (account.ExpiresAt <= DateTimeOffset.UtcNow) throw new ConnectionFailure("connection", "expired_access", "The connection needs renewal before inference.");
        return account;
    }

    private static string AccountKey(SavedAccount account) => CatalogIdentity.Key("chatgpt", account.Issuer + "\0" + account.Subject);

    public async Task<string?> ModelCatalogAccountAsync(CancellationToken ct = default)
    {
        using var lease = await store.LockAsync(ct);
        var state = store.Load();
        var account = state.Accounts.FirstOrDefault(a => a.ClientId == state.ActiveClientId);
        return account is { Subject.Length: > 0, RefreshToken.Length: > 0, PlanEnabled: true } ? AccountKey(account) : null;
    }

    public async Task<IReadOnlyList<AvailableModel>> ModelsAsync(CancellationToken ct = default) => (await ModelCatalogAsync(ct)).Models;

    public async Task<AccountModelCatalog> ModelCatalogAsync(CancellationToken ct = default)
    {
        var account = await CredentialsAsync(ct);
        if (string.IsNullOrWhiteSpace(account.Subject)) throw new ConnectionFailure("connection", "invalid_identity", "Reconnect ChatGPT to load models.");
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.openai.com/v1/models");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) throw ProviderProtocol.Failure((int)response.StatusCode, body, RequestId(response));
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array)
            throw new ConnectionFailure("inference", "invalid_model_catalog", "The account model catalog has an unexpected format.");
        var available = models.EnumerateArray().Where(m => ProviderProtocol.String(m, "visibility") == "list")
            .Select(m => ChatGptReasoningCatalog.ParseModel(m))
            .Where(m => m.Slug.Length > 0).ToArray();
        if (available.Any(m => m.ReasoningOptions is null || m.DefaultReasoning is null))
        {
            var supplement = await ChatGptReasoningCatalog.LoadAsync(http, ct).ConfigureAwait(false);
            available = available.Select(m => ChatGptReasoningCatalog.Supplement(m, supplement)).ToArray();
        }
        return new AccountModelCatalog(AccountKey(account), available);
    }

    public async Task SelectModelAsync(string model, CancellationToken ct = default, string? reasoningEffort = null)
    {
        var effort = reasoningEffort;
        var status = await StatusAsync(ct);
        var selected = status.Accounts.FirstOrDefault(a => a.ClientId == status.ActiveClientId);
        if (selected?.Model == model && selected.ReasoningEffort == effort) return;
        var available = await ModelsAsync(ct);
        var selectedModel = available.FirstOrDefault(m => m.Slug == model);
        if (selectedModel is null) throw new ConnectionFailure("inference", "model_not_available", "Select a model from this account's current catalog.");
        if (effort is not null && (selectedModel.ReasoningOptions is null || !selectedModel.ReasoningOptions.Any(o => o.Effort == effort)))
            throw new ConnectionFailure("inference", "unsupported_reasoning_effort", "Select a reasoning setting from this model's current catalog.");
        using var lease = await store.LockAsync(ct);
        var state = store.Load();
        if (state.ActiveClientId != status.ActiveClientId) throw new ConnectionFailure("connection", "account_changed", "The active account changed; reload models.");
        Active(state).Model = model; Active(state).ModelEffort = effort; store.Save(state);
    }

    public async Task<InferenceResult> DefineAsync(LookupSample sample, Action<string>? delta = null, CancellationToken ct = default, string? model = null, string? reasoningEffort = null)
    {
        var result = await InferAsync(DefinitionFormat.Prompt(sample) + "\n" + DefinitionFormat.Source(sample),
            delta, ct, model, reasoningEffort, DefinitionFormat.TextConfig);
        return result with { Definition = DefinitionFormat.Parse(result.Text, sample.Word) };
    }

    public async Task<InferenceResult> TranslateAsync(LookupSample sample, Action<string>? delta = null, CancellationToken ct = default, string? model = null, string? reasoningEffort = null)
    {
        var result = await InferAsync(TranslationPrompt.Create(sample), delta, ct, model, reasoningEffort, TranslationPrompt.TextConfig).ConfigureAwait(false);
        var translation = TranslationPrompt.Parse(result.Text);
        return result with { Text = translation.Text, TranslationHighlight = translation.Highlight };
    }

    private async Task<InferenceResult> InferAsync(string input, Action<string>? delta, CancellationToken ct, string? model, string? reasoningEffort, object? textConfig = null)
    {
        var timer = Stopwatch.StartNew();
        var account = await CredentialsAsync(ct);
        var selectedModel = model ?? account.Model;
        if (string.IsNullOrWhiteSpace(selectedModel)) throw new ConnectionFailure("inference", "model_not_selected", "Load the current models and select one first.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
        var body = new Dictionary<string, object>
        {
            ["model"] = selectedModel, ["input"] = new[] { new { role = "user", content = input } }, ["store"] = false, ["stream"] = true
        };
        var effort = reasoningEffort ?? (model is null && selectedModel == account.Model ? account.ModelEffort : null);
        if (effort is not null) body["reasoning"] = new { effort };
        if (textConfig is not null) body["text"] = textConfig;
        request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        var requestId = RequestId(response);
        if (!response.IsSuccessStatusCode)
            throw ProviderProtocol.Failure((int)response.StatusCode, await response.Content.ReadAsStringAsync(ct), requestId);
        // The real plan route returned valid SSE frames without a Content-Type header.
        // Validate frames and the terminal event rather than rejecting a missing MIME declaration.
        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(90));
        var result = await ProviderProtocol.ReadStreamAsync(stream, timer, delta, requestId, deadline.Token);
        return result with { Model = selectedModel, ReasoningEffort = effort };
    }

    private static string? RequestId(HttpResponseMessage response) => response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;
}
