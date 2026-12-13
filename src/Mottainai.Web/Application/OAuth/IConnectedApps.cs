namespace Mottainai.Web.Application.OAuth;

/// <summary>
/// The MCP connections (OpenIddict authorisations) of a person: what Account → Connected apps lists, and how a connection or all of a person's connections are ended.
/// Revoking is immediate: the guard checks the authorisation on every call (ADR 0014) and refresh refuses it.
/// </summary>
public interface IConnectedApps
{
    Task<IReadOnlyList<ConnectedApp>> ListAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Ends one connection of this person and returns it. Null when it does not exist or is not theirs (the same answer, so ids cannot be probed).</summary>
    Task<ConnectedApp?> RevokeAsync(Guid userId, string authorizationId, CancellationToken cancellationToken);

    /// <summary>Ends every connection of a person (they left the family). Returns how many there were.</summary>
    Task<int> RevokeAllAsync(Guid userId, CancellationToken cancellationToken);
}
