using System.Security.Cryptography;
using System.Text.Json;
using OpenIddict.Abstractions;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>Dynamic Client Registration (RFC 7591), the fallback when a client has no metadata document (MCP Inspector, other tools). Locked down: public clients only, the same document rules, exact redirect URIs.</summary>
public sealed class DynamicClientRegistrar(IServiceScopeFactory scopes, McpUrls urls, McpClientBudgets budgets, TimeProvider clock)
{
    public const int MaxBodyBytes = 16 * 1024;

    public async Task<RegistrationResult> RegisterAsync(JsonElement body, CancellationToken cancellationToken)
    {
        if (!McpClientDocuments.TryParse(body, requireName: false, out var document, out var error))
        {
            return RegistrationResult.Invalid(error.Contains("redirect", StringComparison.Ordinal) ? "invalid_redirect_uri" : "invalid_client_metadata", error);
        }

        if (!budgets.NewRegisteredClients.TryTake())
        {
            return RegistrationResult.TooMany();
        }

        var clientId = "mcp-" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        await using var scope = scopes.CreateAsyncScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var now = clock.GetUtcNow();
        await applications.CreateAsync(McpDynamicClients.Describe(clientId, document!, "dcr", urls, now, metadataExpiresAt: null), cancellationToken);
        return RegistrationResult.Created(clientId, document!, now);
    }
}

public sealed record RegistrationResult(string? ClientId, McpClientDocument? Document, DateTimeOffset IssuedAt, string? Error, string? Description, bool RateLimited)
{
    public static RegistrationResult Created(string clientId, McpClientDocument document, DateTimeOffset at) => new(clientId, document, at, null, null, false);

    public static RegistrationResult Invalid(string error, string description) => new(null, null, default, error, description, false);

    public static RegistrationResult TooMany() => new(null, null, default, "temporarily_unavailable", "too-many-registrations", true);
}
