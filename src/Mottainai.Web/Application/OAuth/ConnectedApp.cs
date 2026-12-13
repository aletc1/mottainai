namespace Mottainai.Web.Application.OAuth;

/// <summary>
/// One MCP connection as Account → Connected apps shows it. <c>ClientName</c> is what the client called itself (unverified); <c>ClientHost</c> is the host that identifies it
/// (its metadata document, or the host of its redirect URI); <c>LastUsedAt</c> is the latest token issued for it.
/// </summary>
public sealed record ConnectedApp(string Id, string ClientName, string? ClientHost, IReadOnlyList<string> Scopes, DateTimeOffset ConnectedAt, DateTimeOffset? LastUsedAt);
