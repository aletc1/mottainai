namespace Mottainai.Web.Domain.Market;

/// <summary>One session of 1-minute bars, cached for a short time. Never filled in advance for the catalogue: only for an asset page that is open.</summary>
public sealed class MarketIntradayCache
{
    public Guid InstrumentId { get; set; }

    public DateOnly SessionDate { get; set; }

    public required string Bars { get; set; }

    public DateTimeOffset FetchedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public required string Source { get; set; }
}
