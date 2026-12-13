namespace Mottainai.Web.Domain.Market;

/// <summary>What the source reports about an instrument's dividends: the annual rate it states, the payout ratio and the next ex-dividend date.</summary>
public sealed class MarketDividendStats
{
    public Guid InstrumentId { get; set; }

    public decimal? AnnualRate { get; set; }

    public DateOnly? NextExDate { get; set; }

    public decimal? PayoutRatio { get; set; }

    public DistributionKind Distribution { get; set; }

    public required string Source { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
