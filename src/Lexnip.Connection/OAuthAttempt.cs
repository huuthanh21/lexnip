using System.Security.Cryptography;
using System.Text;

namespace Lexnip.Connection;

internal sealed class OAuthAttempt(string hostId, string redirectUri, SavedAccount? previous)
{
    internal const string Scopes = "openid profile email offline_access resource.invoke chatgpt.tokens.use.direct";
    internal string State { get; } = RandomValue();
    internal string Nonce { get; } = RandomValue();
    internal string Verifier { get; } = RandomValue(64);
    internal string RedirectUri { get; } = redirectUri;
    internal SavedAccount? Previous { get; } = previous;
    private readonly DateTimeOffset created = DateTimeOffset.UtcNow;
    private bool consumed;
    internal string? IssuedClientId { get; private set; }
    internal static string RandomValue(int size = 32) => Base64Url(RandomNumberGenerator.GetBytes(size));
    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal string AuthorizationUrl()
    {
        var values = new Dictionary<string, string>
        {
            ["client_id"] = Previous?.ClientId ?? "dynamic_agent_client",
            ["ext_agent_host_id"] = hostId, ["response_type"] = "code", ["redirect_uri"] = RedirectUri,
            ["scope"] = Scopes, ["resource"] = "https://api.openai.com/v1", ["state"] = State,
            ["nonce"] = Nonce, ["code_challenge_method"] = "S256",
            ["code_challenge"] = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier)))
        };
        if (Previous is null) values["agent_name_hint"] = "Lexnip";
        else if (Previous.IdToken.Length > 0) values["id_token_hint"] = Previous.IdToken;
        if (Previous?.Subject.Length > 0 && !Previous.PlanEnabled) values["prompt"] = "consent";
        return "https://auth.openai.com/api/accounts/authorize?" + string.Join("&", values.Select(x =>
            Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value)));
    }

    internal (string Code, string ClientId) AcceptCallback(IReadOnlyDictionary<string, string> query)
    {
        if (consumed || DateTimeOffset.UtcNow - created > TimeSpan.FromMinutes(10))
            throw new ConnectionFailure("connection", "expired_attempt", "Start a new sign-in attempt.");
        if (!query.TryGetValue("state", out var state) || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(State), Encoding.UTF8.GetBytes(state)))
            throw new ConnectionFailure("connection", "state_mismatch", "Unexpected sign-in callback rejected.");
        consumed = true;
        if (query.ContainsKey("error"))
            throw new ConnectionFailure("permission", "consent_not_completed", "Sign-in or consent was declined. Continue with ChatGPT when ready.");
        var clientId = query.GetValueOrDefault("client_id") ?? Previous?.ClientId;
        if (string.IsNullOrWhiteSpace(clientId) || clientId == "dynamic_agent_client" ||
            (Previous is not null && clientId != Previous.ClientId))
            throw new ConnectionFailure("permission", "invalid_registration", "The callback did not match a valid Lexnip client registration.");
        IssuedClientId = clientId;
        if (!query.TryGetValue("code", out var code) || string.IsNullOrWhiteSpace(code))
            throw new ConnectionFailure("connection", "missing_code", "Sign-in returned no authorization code.");
        return (code, clientId);
    }

    internal static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            var key = Uri.UnescapeDataString(pair[0].Replace('+', ' '));
            if (!result.TryAdd(key, pair.Length == 2 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : ""))
                throw new ConnectionFailure("connection", "duplicate_callback_field", "Ambiguous sign-in callback rejected.");
        }
        return result;
    }
}
