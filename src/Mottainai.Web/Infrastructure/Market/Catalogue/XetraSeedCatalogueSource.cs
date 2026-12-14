using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>
/// The catalogue: every stock, ETF, ETC and ETN Xetra lists, then those only Börse Frankfurt lists (its foreign shares: Tokyo, Hong Kong, Sydney…), plus the curated seed (cryptocurrencies,
/// indices, commodities, the cash account). Order is the seed's editorial order for the instruments it names (each only if a file lists it, so a wrong ISIN in the seed cannot create an
/// instrument); the rest has no rank and sorts by name. The stored source name stays "xetra": renaming it would orphan every <c>broker_catalog</c> row.
/// </summary>
public sealed class XetraSeedCatalogueSource(IXetraInstrumentSource xetra, IFrankfurtInstrumentSource frankfurt, MarketSeed seed) : IBrokerCatalogSource
{
    private static readonly string[] Types = ["CS", "ETF", "ETC", "ETN"];

    public string Name => "xetra";

    /// <summary>Both files or nothing: a run on Xetra alone would retire every Frankfurt-only instrument.</summary>
    public async Task<IReadOnlyList<CatalogueEntry>> FetchAsync(CancellationToken cancellationToken)
    {
        // One after the other: when the first fails the second is never started (two parallel downloads would leave one running after the run failed).
        var fromXetra = await xetra.GetAllAsync(cancellationToken);
        var fromFrankfurt = await frankfurt.GetAllAsync(cancellationToken);

        return Build(fromXetra, fromFrankfurt, seed);
    }

    public static IReadOnlyList<CatalogueEntry> Build(IReadOnlyList<XetraInstrument> xetra, IReadOnlyList<XetraInstrument> frankfurt, MarketSeed seed)
    {
        var ranks = new Dictionary<string, (int Rank, string? Name)>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < seed.Order.Count; i++)
        {
            ranks.TryAdd(seed.Order[i].Key, (i + 1, seed.Order[i].Name));
        }

        var names = (seed.Names ?? []).GroupBy(n => n.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var entries = new List<CatalogueEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The home market comes from Frankfurt's row even where Xetra's row wins the instrument.
        var homeMics = frankfurt.Where(f => !string.IsNullOrWhiteSpace(f.PrimaryMic)).GroupBy(f => f.Isin, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().PrimaryMic!.Trim().ToUpperInvariant(), StringComparer.OrdinalIgnoreCase);

        // Xetra first, so an ISIN both files list keeps Xetra's row (its currency is the one the instrument trades in).
        var rows = xetra.Select(i => (Instrument: i, FromFrankfurt: false)).Concat(frankfurt.Select(i => (Instrument: i, FromFrankfurt: true)));
        foreach (var (instrument, fromFrankfurt) in rows.Where(r => r.Instrument.InstrumentType is { } t && Types.Contains(t) && seen.Add(r.Instrument.Isin)))
        {
            var isEtp = instrument.InstrumentType != "CS";
            var isin = instrument.Isin.ToUpperInvariant();
            ranks.TryGetValue(isin, out var curated);
            names.TryGetValue(isin, out var seedName);

            // The exchange name is kept as a search alias whenever a nicer name replaces it, so "SPACE EXPL.TECHS." still finds SpaceX.
            var name = curated.Name ?? seedName?.Name ?? instrument.Name;
            string[] aliases = [.. (seedName?.Aliases ?? []), .. name == instrument.Name ? [] : new[] { instrument.Name }];

            entries.Add(new CatalogueEntry(
                isin,
                isin,
                name,
                instrument.InstrumentType!,
                null,
                instrument.Mnemonic,
                isEtp ? EtpIssuers.FromName(instrument.Name) : CountryNames.FromIsin(instrument.Isin),
                isEtp || CountryNames.FromIsin(instrument.Isin) is null ? null : instrument.Isin[..2].ToUpperInvariant(),
                // Frankfurt's currency is its own trading currency (EUR for a Tokyo share): the first history load finds the real one.
                fromFrankfurt ? null : instrument.Currency,
                null, // the venue that prices it follows its Yahoo symbol, once known
                null,
                null,
                null,
                curated.Rank == 0 ? null : curated.Rank,
                [],
                [],
                aliases,
                isEtp ? null : homeMics.GetValueOrDefault(isin)));
        }

        foreach (var item in seed.Instruments)
        {
            ranks.TryGetValue(item.Key, out var curated);
            entries.Add(new CatalogueEntry(
                item.Key,
                null,
                item.Name,
                "Seed",
                Enum.Parse<AssetClass>(item.Class, ignoreCase: true),
                item.DisplayTicker,
                item.Subtitle,
                item.Country,
                item.Currency,
                item.Venue,
                item.Symbol,
                item.WikidataId,
                item.Description,
                curated.Rank == 0 ? null : curated.Rank,
                [],
                [],
                []));
        }

        return entries;
    }
}
