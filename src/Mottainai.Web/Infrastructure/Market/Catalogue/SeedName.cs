namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>
/// A readable name and extra search titles for a catalogue instrument whose exchange name is a truncated string ("SPACE EXPL.TECHS. CL.A"), without giving it a place in the curated order.
/// <c>Aliases</c> are found by search and never shown. The exchange's own name is kept as an alias by the catalogue, so it still finds the instrument.
/// </summary>
public sealed record SeedName(string Key, string? Name = null, string[]? Aliases = null);
