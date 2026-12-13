namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>A curated instrument that no catalogue lists: a cryptocurrency, an index, a commodity or the cash account. <c>Class</c> is an <c>AssetClass</c> name.</summary>
public sealed record SeedInstrument(string Key, string Name, string Class, string? Symbol, string? Subtitle, string? Country, string? Currency, string? DisplayTicker, string? WikidataId, string? Description, string? Venue = null);
