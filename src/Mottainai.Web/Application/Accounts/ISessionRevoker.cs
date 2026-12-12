namespace Mottainai.Web.Application.Accounts;

/// <summary>Revokes server-side sessions. Tracks the deletion; the handler saves. Revoking is deleting the rows, so the cookie stops working at once.</summary>
public interface ISessionRevoker
{
    Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken);
}
