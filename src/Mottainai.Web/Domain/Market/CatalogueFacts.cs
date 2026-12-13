namespace Mottainai.Web.Domain.Market;

/// <summary>What a catalogue states about an instrument, as received: its own type text, the ISIN, its sector text, and a class the curated seed assigns.</summary>
public sealed record CatalogueFacts(string RawType, string? Isin, string? SectorText, AssetClass? SeedClass);
