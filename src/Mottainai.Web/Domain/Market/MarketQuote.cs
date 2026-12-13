namespace Mottainai.Web.Domain.Market;

/// <summary>The latest quote of an instrument, with the source and the time it was fetched.</summary>
public sealed class MarketQuote
{
    public Guid InstrumentId { get; set; }

    public decimal Price { get; set; }

    public decimal? Change { get; set; }

    public decimal? ChangePercent { get; set; }

    public decimal? DayLow { get; set; }

    public decimal? DayHigh { get; set; }

    public decimal? Low52Week { get; set; }

    public decimal? High52Week { get; set; }

    public decimal? PreviousClose { get; set; }

    public long? Volume { get; set; }

    public string? Exchange { get; set; }

    public required string Currency { get; set; }

    public DateTimeOffset? MarketTime { get; set; }

    public required string Source { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
