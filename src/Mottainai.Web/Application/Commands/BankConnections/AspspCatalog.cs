using Microsoft.Extensions.Caching.Memory;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>
/// The banks a connector can reach, kept in memory for an hour: the list is long, changes rarely and the picker asks for it on every keystroke of a search. Keyed by the application id,
/// because a sandbox and a production application list different banks.
/// </summary>
public sealed class AspspCatalog(IBankDataProvider provider, IMemoryCache cache)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    public async Task<IReadOnlyList<AspspInfo>> ListAsync(EbApplication connector, string country, CancellationToken cancellationToken)
    {
        var key = $"aspsps|{connector.EbAppId}|{country}";
        if (cache.TryGetValue(key, out IReadOnlyList<AspspInfo>? cached) && cached is not null)
        {
            return cached;
        }

        var list = await provider.ListAspspsAsync(ToBankConnector(connector), country, cancellationToken);
        cache.Set(key, list, Lifetime);

        return list;
    }

    public static BankConnector ToBankConnector(EbApplication connector) => new(connector.EbAppId!, connector.KeyVaultKeyName!);
}
