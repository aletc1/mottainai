namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// The person's approval of one MCP authorisation request, minted by the consent API and consumed (deleted) by <c>/oauth/authorize</c>. Single use:
/// the row is the proof, so deleting it is what spends it. Global table (like <c>auth_sessions</c>): it is read before OpenIddict knows the tenant.
/// The id is the SHA-256 of the cookie value, so a database reader cannot replay a ticket.
/// </summary>
public sealed class OAuthConsentTicket
{
    /// <summary>Hex SHA-256 of the random ticket id that lives in the cookie.</summary>
    public required string Id { get; init; }

    public Guid UserId { get; init; }

    /// <summary>The tenant fixed at consent (ADR 0015): the session's own tenant, never taken from the request.</summary>
    public Guid BoundTenantId { get; init; }

    public required string ClientId { get; init; }

    public required string RedirectUri { get; init; }

    public required string CodeChallenge { get; init; }

    /// <summary>Space-separated granted scopes.</summary>
    public required string Scopes { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }
}
