namespace Mottainai.MarketTools;

/// <summary>One instrument to check. <c>Class</c> is stock, etp, crypto, index, commodity or cash; the optional fields are curated knowledge (a Yahoo symbol, a Wikidata id, the ticker the explorer shows).</summary>
internal sealed record SampleAsset(string Isin, string Name, string Class, string? Symbol = null, string? WikidataId = null, string? Ticker = null);
