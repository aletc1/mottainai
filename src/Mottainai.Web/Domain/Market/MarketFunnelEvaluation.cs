namespace Mottainai.Web.Domain.Market;

/// <summary>
/// The outcome for one stock in one run (global reference data: ADR 0017): the stage it stopped at (5 when scored), why (<c>Reason</c> is <c>Data</c> or <c>Filter</c>, with the rule and the value), the ratios the rules used,
/// the percentiles and score, the global rank and the valuation range (JSON). The rank of every scored company is kept, not only the top, so a hysteresis can be added later. Never updated.
/// </summary>
public sealed class MarketFunnelEvaluation
{
    public Guid RunId { get; set; }

    public Guid InstrumentId { get; set; }

    public HomeRegion? Region { get; set; }

    public string? Country { get; set; }

    public string? SectorKey { get; set; }

    public string? IndustryKey { get; set; }

    public ClassificationOrigin? ClassificationOrigin { get; set; }

    public int Stage { get; set; }

    public string? Reason { get; set; }

    public string? FailedRule { get; set; }

    public string? FailedValue { get; set; }

    public decimal? Quality { get; set; }

    public decimal? FcfYield { get; set; }

    public decimal? EvEbitda { get; set; }

    public decimal? NetDebtEbitda { get; set; }

    public decimal? ShareGrowth { get; set; }

    public decimal? Pe { get; set; }

    public decimal? FcfCv { get; set; }

    public decimal? QualityPct { get; set; }

    public decimal? FcfYieldPct { get; set; }

    public decimal? EvEbitdaPct { get; set; }

    public decimal? PricePct { get; set; }

    public decimal? Score { get; set; }

    public string? PeerLevel { get; set; }

    public int? GlobalRank { get; set; }

    public string? Valuation { get; set; }
}
