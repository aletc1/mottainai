namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The ratios of a company in one run and its percentiles (within its sector, or against everyone when the sector is small: <c>PeerLevel</c>).</summary>
public sealed record FunnelRatiosDto(
    decimal? Quality,
    decimal? FcfYield,
    decimal? EvEbitda,
    decimal? NetDebtEbitda,
    decimal? ShareGrowth,
    decimal? Pe,
    decimal? FcfCv,
    decimal? QualityPct,
    decimal? FcfYieldPct,
    decimal? EvEbitdaPct,
    decimal? PricePct,
    decimal? Score,
    string? PeerLevel);
