using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// One instrument as a catalogue source states it, ready to be upserted. <c>Key</c> is the ISIN, or a slug for a curated instrument that has none (a cryptocurrency, an index, the cash
/// account). <c>Aliases</c> are extra titles the instrument is found by (never shown). <c>SeedClass</c> is set when the curated seed decides the class; otherwise the class is derived from <c>RawType</c> by <see cref="AssetClassifier"/>.
/// </summary>
public sealed record CatalogueEntry(
    string Key,
    string? Isin,
    string Name,
    string RawType,
    AssetClass? SeedClass,
    string? DisplayTicker,
    string? Subtitle,
    string? Country,
    string? Currency,
    string? Venue,
    string? YahooSymbol,
    string? WikidataId,
    string? Description,
    int? PopularityRank,
    string[] Derivatives,
    string[] Indices,
    string[] Aliases,
    string? HomeMic = null);
