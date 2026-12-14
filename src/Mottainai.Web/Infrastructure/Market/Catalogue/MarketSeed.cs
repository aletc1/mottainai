using System.Text.Json;

namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>
/// The curated seed (<c>market-seed.json</c>, embedded like the MCC map): the instruments no catalogue lists, with their Yahoo symbols, and an editorial order. The order is **curated**,
/// not a popularity ranking from any broker; an ISIN in it only ranks an instrument the catalogue already lists. <c>Names</c> gives a catalogue instrument a readable name and search aliases, with no rank. Overrides made in /admin are rows, not edits of this file.
/// </summary>
public sealed record MarketSeed(IReadOnlyList<SeedInstrument> Instruments, IReadOnlyList<SeedOrderItem> Order, IReadOnlyList<SeedName>? Names = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static MarketSeed Load()
    {
        using var stream = typeof(MarketSeed).Assembly.GetManifestResourceStream("market-seed.json") ?? throw new InvalidOperationException("market-seed.json is not embedded.");

        return JsonSerializer.Deserialize<MarketSeed>(stream, Json) ?? throw new InvalidOperationException("market-seed.json is empty.");
    }
}
