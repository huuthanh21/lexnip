using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Lexnip.Connection;

internal sealed class AntigravityOAuthAttempt
{
    internal const string RedirectUri = "http://localhost:51121/oauth-callback";
    // Public desktop registration used by pi-antigravity, not a Lexnip-issued OAuth identity.
    internal string ClientId { get; } = Environment.GetEnvironmentVariable("LEXNIP_ANTIGRAVITY_CLIENT_ID") ??
        Encoding.UTF8.GetString(Convert.FromBase64String("MTA3MTAwNjA2MDU5MS10bWhzc2luMmgyMWxjcmUyMzV2dG9sb2poNGc0MDNlcC5hcHBzLmdvb2dsZXVzZXJjb250ZW50LmNvbQ=="));
    internal string ClientSecret { get; } = Environment.GetEnvironmentVariable("LEXNIP_ANTIGRAVITY_CLIENT_SECRET") ??
        Encoding.UTF8.GetString(Convert.FromBase64String("R09DU1BYLUs1OEZXUjQ4NkxkTEoxbUxCOHNYQzR6NnFEQWY="));
    internal string Verifier { get; } = Random();
    internal string State { get; } = Random();
    bool consumed;
    static string Random() => Url64(RandomNumberGenerator.GetBytes(32));
    static string Url64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    internal string AuthorizationUrl()
    {
        var fields = new Dictionary<string, string>
        {
            ["client_id"] = ClientId, ["response_type"] = "code", ["redirect_uri"] = RedirectUri,
            ["scope"] = string.Join(' ', new[] { "aicode", "cloud-platform", "userinfo.email", "userinfo.profile", "cclog", "experimentsandconfigs" }.Select(s => "https://www.googleapis.com/auth/" + s)),
            ["state"] = State, ["code_challenge"] = Url64(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))),
            ["code_challenge_method"] = "S256", ["access_type"] = "offline", ["prompt"] = "consent"
        };
        return "https://accounts.google.com/o/oauth2/v2/auth?" + string.Join('&', fields.Select(f => Uri.EscapeDataString(f.Key) + "=" + Uri.EscapeDataString(f.Value)));
    }
    internal string AcceptCallback(IReadOnlyDictionary<string, string> fields)
    {
        if (consumed) throw AntigravityConnection.Failure("antigravity_callback_used", "Sign-in callback was already used.");
        if (!fields.TryGetValue("state", out var state) || state != State)
            throw AntigravityConnection.Failure("state_mismatch", "Unexpected sign-in callback rejected.");
        if (fields.ContainsKey("error")) throw AntigravityConnection.Failure("antigravity_consent_denied", "Google sign-in was not completed. Your previous connection is preserved.");
        if (!fields.TryGetValue("code", out var code) || string.IsNullOrWhiteSpace(code))
            throw AntigravityConnection.Failure("antigravity_missing_code", "Google returned no sign-in code.");
        consumed = true; return code;
    }
}

public sealed partial class AntigravityConnection
{
    const string TokenEndpoint = "https://oauth2.googleapis.com/token";

    public async Task SignInAsync(CancellationToken ct = default)
    {
        var generation = Volatile.Read(ref signInGeneration);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.Token, signInLifetime.Token);
        operation.CancelAfter(TimeSpan.FromMinutes(5));
        using var listener = new HttpListener();
        listener.Prefixes.Add("http://localhost:51121/");
        try { listener.Start(); }
        catch (HttpListenerException) { throw Failure("antigravity_callback_unavailable", "Could not open the Google sign-in callback. Close other Antigravity sign-in windows and try again."); }
        var attempt = new AntigravityOAuthAttempt();
        Process.Start(new ProcessStartInfo(attempt.AuthorizationUrl()) { UseShellExecute = true });
        while (true)
        {
            var context = await listener.GetContextAsync().WaitAsync(operation.Token).ConfigureAwait(false);
            if (context.Request.RemoteEndPoint is not { } remote || !IPAddress.IsLoopback(remote.Address) ||
                context.Request.Url?.AbsolutePath != "/oauth-callback" || context.Request.HttpMethod != "GET")
            { context.Response.StatusCode = 404; context.Response.Close(); continue; }
            try
            {
                var code = attempt.AcceptCallback(OAuthAttempt.ParseQuery(context.Request.Url.Query));
                await CompleteSignInAsync(attempt, code, generation, operation.Token).ConfigureAwait(false);
                await CallbackPageAsync(context.Response, "Google sign-in complete. Return to Lexnip.").ConfigureAwait(false);
                return;
            }
            catch (ConnectionFailure failure) when (failure.Code is "state_mismatch" or "duplicate_callback_field")
            { await CallbackPageAsync(context.Response, "Unexpected callback rejected. The original sign-in is still waiting.", 400).ConfigureAwait(false); }
            catch
            { await CallbackPageAsync(context.Response, "Sign-in could not complete. Return to Lexnip Settings for guidance.", 400).ConfigureAwait(false); throw; }
        }
    }
    internal async Task CompleteSignInAsync(AntigravityOAuthAttempt attempt, string code, int generation, CancellationToken ct)
    {
        using var tokens = await TokenAsync(new()
        {
            ["client_id"] = attempt.ClientId, ["client_secret"] = attempt.ClientSecret, ["grant_type"] = "authorization_code",
            ["code"] = code, ["redirect_uri"] = AntigravityOAuthAttempt.RedirectUri, ["code_verifier"] = attempt.Verifier
        }, ct).ConfigureAwait(false);
        var account = ParseTokens(tokens.RootElement, null, attempt.ClientId, attempt.ClientSecret);
        var discovered = await DiscoverProjectAsync(account.AccessToken, ct).ConfigureAwait(false);
        using var identityRequest = new HttpRequestMessage(HttpMethod.Get, "https://www.googleapis.com/oauth2/v1/userinfo?alt=json");
        identityRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
        using var identityResponse = await http.SendAsync(identityRequest, ct).ConfigureAwait(false);
        if (!identityResponse.IsSuccessStatusCode) throw HttpFailure(identityResponse.StatusCode);
        using var identity = JsonDocument.Parse(await identityResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        var address = identity.RootElement.TryGetProperty("email", out var email) ? email.GetString() : null;
        account = account with { Project = discovered.Project ?? FallbackProject(address ?? "antigravity-default"), Endpoint = discovered.Endpoint, Email = address };
        using var lease = await store.LockAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (generation != Volatile.Read(ref signInGeneration)) throw new OperationCanceledException(ct);
        store.Save(account);
    }
    static async Task CallbackPageAsync(HttpListenerResponse response, string text, int status = 200)
    {
        response.StatusCode = status; response.ContentType = "text/html; charset=utf-8";
        response.Headers["Cache-Control"] = "no-store"; response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        var bytes = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Lexnip</title><p>" + WebUtility.HtmlEncode(text) + "</p>");
        response.ContentLength64 = bytes.Length;
        try { await response.OutputStream.WriteAsync(bytes).ConfigureAwait(false); }
        catch (IOException) { }
        finally { response.Close(); }
    }
    async Task<JsonDocument> TokenAsync(Dictionary<string, string> fields, CancellationToken ct)
    {
        using var response = await http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(fields), ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            // Do not include provider error bodies: they can contain account or token material.
            var invalidGrant = false;
            if (response.StatusCode == HttpStatusCode.BadRequest)
                try
                {
                    using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                    invalidGrant = error.RootElement.TryGetProperty("error", out var code) && code.ValueKind == JsonValueKind.String && code.GetString() == "invalid_grant";
                }
                catch (JsonException) { }
            throw Failure(invalidGrant ? "antigravity_invalid_grant" : "antigravity_token_failed",
                "Google could not renew or complete sign-in. Reconnect Antigravity in Settings.");
        }
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }
    internal static AntigravityAccount ParseTokens(JsonElement tokens, AntigravityAccount? previous, string clientId, string clientSecret)
    {
        var access = tokens.TryGetProperty("access_token", out var accessValue) ? accessValue.GetString() : null;
        var refresh = tokens.TryGetProperty("refresh_token", out var refreshValue) ? refreshValue.GetString() ?? previous?.RefreshToken : previous?.RefreshToken;
        if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(refresh) ||
            !tokens.TryGetProperty("expires_in", out var expires) || !expires.TryGetInt64(out var seconds) || seconds <= 0 || seconds > 86400 ||
            !tokens.TryGetProperty("token_type", out var type) || !string.Equals(type.GetString(), "Bearer", StringComparison.OrdinalIgnoreCase))
            throw Failure("antigravity_invalid_tokens", "Google returned incomplete sign-in credentials. Your previous connection is preserved.");
        return new(access, refresh, DateTimeOffset.UtcNow.AddSeconds(seconds), previous?.Project ?? "", previous?.Endpoint ?? DefaultEndpoint,
            previous?.Email, clientId, clientSecret, previous?.GrantId ?? Guid.NewGuid().ToString("N"));
    }
    async Task<AntigravityAccount> CredentialsAsync(CancellationToken ct)
    {
        using var lease = await store.LockAsync(ct).ConfigureAwait(false);
        var account = store.Load() ?? throw Failure("antigravity_not_connected", "Connect Antigravity in Settings first.");
        if (string.IsNullOrWhiteSpace(account.Email) && string.IsNullOrWhiteSpace(account.GrantId))
        {
            account = account with { GrantId = Guid.NewGuid().ToString("N") };
            store.Save(account);
        }
        if (account.ExpiresAt <= DateTimeOffset.UtcNow.AddMinutes(5))
        {
            try
            {
                using var tokens = await TokenAsync(new()
                {
                    ["client_id"] = account.ClientId, ["client_secret"] = account.ClientSecret,
                    ["refresh_token"] = account.RefreshToken, ["grant_type"] = "refresh_token"
                }, ct).ConfigureAwait(false);
                account = ParseTokens(tokens.RootElement, account, account.ClientId, account.ClientSecret);
                ct.ThrowIfCancellationRequested(); store.Save(account);
            }
            catch (ConnectionFailure failure) when (failure.Code == "antigravity_invalid_grant") { store.Clear(); throw; }
        }
        return account;
    }
    async Task<(string? Project, string Endpoint)> DiscoverProjectAsync(string access, CancellationToken ct)
    {
        foreach (var endpoint in Endpoints)
        {
            using var request = ApiRequest(endpoint, "loadCodeAssist", access, new { metadata = new { ideType = "ANTIGRAVITY" } });
            using var probe = CancellationTokenSource.CreateLinkedTokenSource(ct); probe.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                using var response = await http.SendAsync(request, probe.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) continue;
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(probe.Token).ConfigureAwait(false));
                var project = ExtractProject(document.RootElement);
                if (!string.IsNullOrWhiteSpace(project)) return (project, endpoint);
                using var projectsRequest = ApiRequest(endpoint, "listCloudAICompanionProjects", access, new { });
                using var projectsResponse = await http.SendAsync(projectsRequest, probe.Token).ConfigureAwait(false);
                if (projectsResponse.IsSuccessStatusCode)
                {
                    using var projects = JsonDocument.Parse(await projectsResponse.Content.ReadAsStringAsync(probe.Token).ConfigureAwait(false));
                    project = ExtractProject(projects.RootElement);
                    if (!string.IsNullOrWhiteSpace(project)) return (project, endpoint);
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            catch (HttpRequestException) { }
        }
        // Same stable consumer-project fallback as Pi. Eligibility is still checked by inference.
        return (null, DefaultEndpoint);
    }
    internal static string FallbackProject(string seed)
    {
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes("antigravity:" + seed));
        bytes[6] = (byte)((bytes[6] & 0x0f) | 0x50); bytes[8] = (byte)((bytes[8] & 0x3f) | 0x80);
        var hex = Convert.ToHexString(bytes.AsSpan(0, 16)).ToLowerInvariant();
        return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";
    }
    internal static string? ExtractProject(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in new[] { "antigravityProjectId", "projectId", "backendProjectId", "userDefinedCloudaicompanionProject", "cloudaicompanionProject", "project" })
            if (root.TryGetProperty(name, out var project))
            {
                if (project.ValueKind == JsonValueKind.String && project.GetString() is { Length: > 0 } id) return id;
                if (project.ValueKind == JsonValueKind.Object && project.TryGetProperty("id", out var nested) && nested.ValueKind == JsonValueKind.String) return nested.GetString();
            }
        foreach (var name in new[] { "projects", "projectIds", "cloudaicompanionProjects" })
            if (root.TryGetProperty(name, out var projects) && projects.ValueKind == JsonValueKind.Array)
                foreach (var item in projects.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } id) return id;
                    if (ExtractProject(item) is { Length: > 0 } nested) return nested;
                }
        return null;
    }
}
