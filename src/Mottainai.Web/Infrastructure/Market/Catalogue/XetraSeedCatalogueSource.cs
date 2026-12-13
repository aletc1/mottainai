using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>
/// The INV-1 catalogue: every stock, ETF, ETC and ETN Xetra lists, plus the curated seed (cryptocurrencies, indices, commodities, the cash account). Order is the seed's editorial order for the
/// instruments it names (each only if the catalogue lists it, so a wrong ISIN in the seed cannot create an instrument); the rest has no rank and sorts by name.
/// </summary>
public sealed class XetraSeedCatalogueSource(IXetraInstrumentSource xetra, MarketSeed seed) : IBrokerCatalogSource
{
    private static readonly string[] Types = ["CS", "ETF", "ETC", "ETN"];

    public string Name => "xetra";

    public async Task<IReadOnlyList<CatalogueEntry>> FetchAsync(CancellationToken cancellationToken) =>
        Build(await xetra.GetAllAsync(cancellationToken), seed);

    public static IReadOnlyList<CatalogueEntry> Build(IReadOnlyList<XetraInstrument> instruments, MarketSeed seed)
    {
        var ranks = new Dictionary<string, (int Rank, string? Name)>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < seed.Order.Count; i++)
        {
            ranks.TryAdd(seed.Order[i].Key, (i + 1, seed.Order[i].Name));
        }

        var entries = new List<CatalogueEntry>();
        foreach (var instrument in instruments.Where(i => i.InstrumentType is { } t && Types.Contains(t)).DistinctBy(i => i.Isin, StringComparer.OrdinalIgnoreCase))
        {
            var isEtp = instrument.InstrumentType != "CS";
            ranks.TryGetValue(instrument.Isin, out var curated);
            entries.Add(new CatalogueEntry(
                instrument.Isin.ToUpperInvariant(),
                instrument.Isin.ToUpperInvariant(),
                curated.Name ?? instrument.Name,
                instrument.InstrumentType!,
                null,
                instrument.Mnemonic,
                isEtp ? EtpIssuers.FromName(instrument.Name) : CountryNames.FromIsin(instrument.Isin),
                isEtp || CountryNames.FromIsin(instrument.Isin) is null ? null : instrument.Isin[..2].ToUpperInvariant(),
                instrument.Currency,
                null, // the venue that prices it follows its Yahoo symbol, once known
                null,
                null,
                null,
                curated.Rank == 0 ? null : curated.Rank,
                [],
                []));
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
                []));
        }

        return entries;
    }
}
