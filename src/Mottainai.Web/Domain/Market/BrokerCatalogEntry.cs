namespace Mottainai.Web.Domain.Market;

/// <summary>The raw row of a catalogue source for an instrument, kept as received (its own type text, sector, issuer, indices, derivatives) so the derived class can always be re-computed.</summary>
public sealed class BrokerCatalogEntry
{
    public required string Source { get; set; }

    public Guid InstrumentId { get; set; }

    public required string RawType { get; set; }

    public string? SectorText { get; set; }

    public string? Country { get; set; }

    public string? Issuer { get; set; }

    public string[] Indices { get; set; } = [];

    public string[] Derivatives { get; set; } = [];

    public int? PopularityRank { get; set; }

    public DateTimeOffset FetchedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }
}
