using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Lexnip.Connection;

internal sealed class IdentityValidator
{
    private readonly ConfigurationManager<OpenIdConnectConfiguration> configuration = new(
        "https://auth.openai.com/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever());

    internal async Task<(string Subject, string Email)> ValidateAsync(string token, string clientId,
        string? nonce, string? expectedSubject, CancellationToken ct)
    {
        var config = await configuration.GetConfigurationAsync(ct);
        for (var attempt = 0; ; attempt++)
        {
            try { return Validate(token, clientId, nonce, expectedSubject, config); }
            catch (SecurityTokenSignatureKeyNotFoundException) when (attempt == 0)
            {
                configuration.RequestRefresh();
                config = await OpenIdConnectConfigurationRetriever.GetAsync(
                    "https://auth.openai.com/.well-known/openid-configuration", new HttpDocumentRetriever { RequireHttps = true }, ct);
            }
        }
    }

    internal static (string Subject, string Email) Validate(string token, string clientId,
        string? nonce, string? expectedSubject, OpenIdConnectConfiguration config)
    {
        if (config.Issuer != "https://auth.openai.com") throw new SecurityTokenInvalidIssuerException();
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidIssuer = "https://auth.openai.com", ValidAudience = clientId,
            IssuerSigningKeys = config.SigningKeys, RequireSignedTokens = true,
            ValidateIssuerSigningKey = true, ValidateIssuer = true, ValidateAudience = true,
            ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.FromSeconds(5),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.RsaSha384, SecurityAlgorithms.RsaSha512,
                SecurityAlgorithms.EcdsaSha256, SecurityAlgorithms.EcdsaSha384, SecurityAlgorithms.EcdsaSha512]
        }, out _);
        var subject = principal.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(subject) || principal.FindFirst("iat") is null ||
            (expectedSubject is not null && subject != expectedSubject)) throw new SecurityTokenValidationException();
        if (nonce is not null && principal.FindFirst("nonce")?.Value != nonce) throw new SecurityTokenValidationException();
        return (subject, principal.FindFirst("email")?.Value ?? "ChatGPT account");
    }
}
