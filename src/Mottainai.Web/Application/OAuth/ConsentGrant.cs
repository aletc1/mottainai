namespace Mottainai.Web.Application.OAuth;

/// <summary>
/// What a person approved on the consent screen, bound to the exact authorisation request (ADR 0015): user, client, redirect URI, PKCE challenge, scopes and the
/// tenant, which is the session's own and never anything the request carried.
/// </summary>
public sealed record ConsentGrant(Guid UserId, Guid TenantId, string ClientId, string RedirectUri, string CodeChallenge, IReadOnlyList<string> Scopes);
