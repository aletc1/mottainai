namespace Mottainai.Web.Domain.Market;

/// <summary>
/// What a source says about an instrument's company now, and the state of its refresh (global reference data: ADR 0017). One row per instrument and source. The market cap is in the
/// quote's currency and in euros (the unit the ranking's threshold is in); the sector and industry are the source's own labels, mapped to the taxonomy elsewhere.
/// </summary>
public sealed class MarketFundamentalSnapshot
{
    public Guid InstrumentId { get; set; }

    public required string Source { get; set; }

    public decimal? MarketCap { get; set; }

    public string? MarketCapCurrency { get; set; }

    public decimal? MarketCapEur { get; set; }

    /// <summary>When the market cap was read (the batched quote reads it for every stock of the catalogue; a fundamentals fetch reads it again).</summary>
    public DateTimeOffset? MarketCapAt { get; set; }

    /// <summary>When the nightly run last asked for the cap, whether it got one or not: a stock with no cap in its quote is not asked again every night.</summary>
    public DateTimeOffset? MarketCapTriedAt { get; set; }

    /// <summary>The price of the batched quote the cap was read with, in <see cref="MarketCapCurrency"/> (INV-6: the funnel reads a price from here because a venue with no calendar has no end-of-day quote).</summary>
    public decimal? Price { get; set; }

    public DateTimeOffset? PriceAt { get; set; }

    public decimal? EnterpriseValue { get; set; }

    public decimal? TrailingPe { get; set; }

    /// <summary>The currency of the accounts, which is not always the one the stock trades in (an ADR, a dual listing).</summary>
    public string? FinancialCurrency { get; set; }

    public DateOnly? LastFiscalYearEnd { get; set; }

    /// <summary>The previous scheduled results date, kept when a fetch finds a later one: a refresh runs first for the stocks whose date has just passed.</summary>
    public DateOnly? LastEarningsDate { get; set; }

    public DateOnly? NextEarningsDate { get; set; }

    public string? SourceSector { get; set; }

    public string? SourceIndustry { get; set; }

    public DateTimeOffset? FetchedAt { get; set; }

    public DateTimeOffset? LastAttemptAt { get; set; }

    /// <summary>The technical code of the last failed attempt (null after a success).</summary>
    public string? LastErrorCode { get; set; }
}
