namespace Mottainai.Web.Application.OAuth;

/// <summary>
/// What the consent screen may show about a client, after the server has verified it: a metadata-document client is (re)fetched with every guard on, and the
/// requested redirect URI must match one the client registered. A client that fails either is simply unknown.
/// </summary>
public interface IMcpClientDirectory
{
    Task<McpClientInfo?> ResolveAsync(string clientId, string redirectUri, CancellationToken cancellationToken);
}
