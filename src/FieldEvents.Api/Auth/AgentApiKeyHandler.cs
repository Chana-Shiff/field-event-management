using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using FieldEvents.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FieldEvents.Api.Auth;

/// <summary>Separate scheme for the Agent (ADR-03). End users cannot call the internal endpoint, and vice versa.</summary>
public sealed class AgentApiKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AgentApiKey";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(AgentApi.ApiKeyHeader, out var provided))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var expected = configuration["AgentAuth:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected) || !FixedTimeEquals(provided.ToString(), expected))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid agent API key."));
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, "Agent")], SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    private static bool FixedTimeEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(left)),
            SHA256.HashData(Encoding.UTF8.GetBytes(right)));
}
