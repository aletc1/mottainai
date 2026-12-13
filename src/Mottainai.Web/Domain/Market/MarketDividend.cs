namespace Mottainai.Web.Domain.Market;

/// <summary>A dividend event.</summary>
public sealed class MarketDividend
{
    public Guid InstrumentId { get; set; }

    public DateOnly ExDate { get; set; }

    public decimal Amount { get; set; }

    public string? Currency { get; set; }

    public required string Source { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
