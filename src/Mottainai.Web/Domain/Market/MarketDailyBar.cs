namespace Mottainai.Web.Domain.Market;

/// <summary>One daily bar: raw and dividend-adjusted close, in the currency the source quotes.</summary>
public sealed class MarketDailyBar
{
    public Guid InstrumentId { get; set; }

    public DateOnly BarDate { get; set; }

    public decimal? Open { get; set; }

    public decimal? High { get; set; }

    public decimal? Low { get; set; }

    public decimal Close { get; set; }

    public decimal AdjClose { get; set; }

    public long? Volume { get; set; }

    public string? Currency { get; set; }

    public required string Source { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
