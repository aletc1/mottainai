using Mottainai.Web.Application.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>A person's connections, read and ended through OpenIddict's managers (the store is global: the subject is the person, the family is bound in every token).</summary>
public sealed class ConnectedApps(IOpenIddictAuthorizationManager authorizations, IOpenIddictApplicationManager applications, IOpenIddictTokenManager tokens) : IConnectedApps
{
    public async Task<IReadOnlyList<ConnectedApp>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var result = new List<ConnectedApp>();
        foreach (var authorization in await ValidOfAsync(userId, cancellationToken))
        {
            result.Add(await DescribeAsync(authorization, cancellationToken));
        }

        return [.. result.OrderByDescending(a => a.ConnectedAt)];
    }

    public async Task<ConnectedApp?> RevokeAsync(Guid userId, string authorizationId, CancellationToken cancellationToken)
    {
        var authorization = await authorizations.FindByIdAsync(authorizationId, cancellationToken);
        if (authorization is null || !string.Equals(await authorizations.GetSubjectAsync(authorization, cancellationToken), userId.ToString("D"), StringComparison.Ordinal))
        {
            return null;
        }

        var described = await DescribeAsync(authorization, cancellationToken);
        await EndAsync(authorization, authorizationId, cancellationToken);
        return described;
    }

    public async Task<int> RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        var all = await ValidOfAsync(userId, cancellationToken);
        foreach (var authorization in all)
        {
            await EndAsync(authorization, (await authorizations.GetIdAsync(authorization, cancellationToken))!, cancellationToken);
        }

        return all.Count;
    }

    // Materialised before anything else runs: a reader left open on the same connection blocks the next command.
    private async Task<List<object>> ValidOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        var all = new List<object>();
        await foreach (var authorization in authorizations.FindBySubjectAsync(userId.ToString("D"), cancellationToken))
        {
            if (await authorizations.HasStatusAsync(authorization, Statuses.Valid, cancellationToken))
            {
                all.Add(authorization);
            }
        }

        return all;
    }

    private async Task EndAsync(object authorization, string authorizationId, CancellationToken cancellationToken)
    {
        await authorizations.TryRevokeAsync(authorization, cancellationToken);
        await tokens.RevokeByAuthorizationIdAsync(authorizationId, cancellationToken);
    }

    private async Task<ConnectedApp> DescribeAsync(object authorization, CancellationToken cancellationToken)
    {
        var id = (await authorizations.GetIdAsync(authorization, cancellationToken))!;
        var application = await applications.FindByIdAsync((await authorizations.GetApplicationIdAsync(authorization, cancellationToken))!, cancellationToken);

        var name = "Unnamed application";
        string? host = null;
        if (application is not null)
        {
            name = await applications.GetDisplayNameAsync(application, cancellationToken) ?? name;
            var clientId = await applications.GetClientIdAsync(application, cancellationToken);
            host = clientId is not null && ClientIdMetadataDocumentResolver.IsMetadataDocumentClientId(clientId)
                ? new Uri(clientId).Host
                : (await applications.GetRedirectUrisAsync(application, cancellationToken)).Select(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) ? uri.Host : null).FirstOrDefault(h => h is not null);
        }

        DateTimeOffset? lastUsed = null;
        await foreach (var token in tokens.FindByAuthorizationIdAsync(id, cancellationToken))
        {
            var created = await tokens.GetCreationDateAsync(token, cancellationToken);
            if (created is not null && (lastUsed is null || created > lastUsed))
            {
                lastUsed = created;
            }
        }

        return new ConnectedApp(
            id, name, host, [.. await authorizations.GetScopesAsync(authorization, cancellationToken)],
            await authorizations.GetCreationDateAsync(authorization, cancellationToken) ?? DateTimeOffset.UnixEpoch, lastUsed);
    }
}
