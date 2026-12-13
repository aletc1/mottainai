namespace Mottainai.Web.Application.OAuth;

/// <summary>Proves, uncached, that a person is still a member of the tenant a connection was bound to at consent. Used on every token request.</summary>
public interface IMcpMembership
{
    Task<bool> IsMemberAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);
}
