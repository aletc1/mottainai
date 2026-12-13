using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>The checks the three consent requests share: the request is a well-formed local authorisation request, and its client is one the server verified.</summary>
internal static class ConsentRequests
{
    public const string Read = "finance.read";
    public const string Write = "finance.write";
    public const string MarketRead = "market.read";
    public const string InvestmentWrite = "investment.write";
    public const string OfflineAccess = "offline_access";

    public readonly record struct Resolved(McpAuthorizeRequest? Request, McpClientInfo? Client, string? Failure);

    public static async Task<Resolved> ResolveAsync(string requestUrl, IMcpClientDirectory clients, CancellationToken cancellationToken)
    {
        if (!McpAuthorizeRequest.TryParse(requestUrl, out var authorize))
        {
            return new Resolved(null, null, "invalid-request");
        }

        var client = await clients.ResolveAsync(authorize.ClientId, authorize.RedirectUri, cancellationToken);
        return client is null ? new Resolved(null, null, "unknown-client") : new Resolved(authorize, client, null);
    }

    /// <summary>What the client asked for, that it also registered, and that this server serves. Read is always among them for a client that registered it: it is not optional.</summary>
    public static IReadOnlyList<string> OfferedScopes(McpAuthorizeRequest request, McpClientInfo client)
    {
        var asked = request.Scopes.Count == 0 ? [Read] : request.Scopes;
        var offered = asked.Where(client.RegisteredScopes.Contains).Where(s => s is Read or Write or MarketRead or InvestmentWrite or OfflineAccess).ToList();
        if (client.RegisteredScopes.Contains(Read) && !offered.Contains(Read))
        {
            offered.Insert(0, Read);
        }

        return offered;
    }
}
