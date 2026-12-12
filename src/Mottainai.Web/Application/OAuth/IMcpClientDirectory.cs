namespace Mottainai.Web.Application.OAuth;

/// <summary>
/// What the consent screen may show about a client, after the server has verified it: a metadata-document client is (re)fetched with every guard on, and the
/// requested redirect URI must match one the client registered. A client that fails either is simply unknown.
/// </summary>
public interface IMcpClientDirectory
{
    Task<McpClientInfo?> ResolveAsync(string clientId, string redirectUri, CancellationToken cancellationToken);
}

/// <param name="ClientId">The OAuth client id.</param>
/// <param name="Name">The name the client gave itself. Self-asserted: the screen marks it unverified and leads with <paramref name="IdentifiedBy"/> or the redirect host.</param>
/// <param name="Source"><c>cimd</c> (a published metadata document), <c>dcr</c> (dynamic registration) or <c>registered</c>.</param>
/// <param name="IdentifiedBy">For a metadata document, the host of the client id URL, which the publisher cannot choose freely. Null otherwise.</param>
/// <param name="RegisteredScopes">The scopes the client registered. A connection can never be granted more.</param>
public sealed record McpClientInfo(string ClientId, string Name, string Source, string? IdentifiedBy, IReadOnlyList<string> RegisteredScopes);
