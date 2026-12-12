namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>
/// A server-side session. The browser's cookie only references <see cref="Id"/>; the ticket is Data-Protected and holds our own claims (user and
/// tenant ids), never provider tokens. Deleting rows revokes sessions. Global table: it is read before the tenant is known.
/// </summary>
public sealed class AuthSession
{
    /// <summary>256 random bits, base64url.</summary>
    public required string Id { get; init; }

    public Guid UserId { get; init; }

    public required byte[] Ticket { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Sliding expiry.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>The cap that sliding renewal never passes.</summary>
    public DateTimeOffset AbsoluteExpiresAt { get; init; }
}
