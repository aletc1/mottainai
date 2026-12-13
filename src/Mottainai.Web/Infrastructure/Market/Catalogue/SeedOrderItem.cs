namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>One place in the curated order: the key of a seed instrument or the ISIN of a catalogue instrument, with a display name for the ones whose catalogue name is a raw upper-case string.</summary>
public sealed record SeedOrderItem(string Key, string? Name);
