namespace Mottainai.MarketTools.Fundamentals;

internal static class EuSample
{
    /// <summary>EU, EEA, United Kingdom and Switzerland: the "Europe" of the design (ISIN country prefixes).</summary>
    public static readonly HashSet<string> Countries =
    [
        "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT", "LV", "LT", "LU", "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE",
        "IS", "LI", "NO", "GB", "CH",
    ];

    public static async Task<List<EuSampleItem>> BuildAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var explorer = await ExplorerUniverse.LoadAsync(services, resolve: false, cancellationToken);
        var items = explorer.Where(e => Countries.Contains(e.Country)).ToDictionary(e => e.Isin, e => new EuSampleItem(e.Isin, e.Name, e.Country, "explorer", null));
        foreach (var member in IndexMembers.Read())
        {
            foreach (var isin in member.Isins.Where(i => i.Length == 12 && Countries.Contains(i[..2])).Take(1))
            {
                items[isin] = items.TryGetValue(isin, out var existing)
                    ? existing with { Source = existing.Source + "+" + member.Index, WikidataLei = member.Lei }
                    : new EuSampleItem(isin, member.Name, isin[..2], member.Index, member.Lei);
            }
        }

        return [.. items.Values.OrderBy(i => i.Isin, StringComparer.Ordinal)];
    }
}
