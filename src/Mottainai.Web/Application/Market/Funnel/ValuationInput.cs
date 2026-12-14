using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>What the valuation range reads about one company: its accounts (one row per fiscal year, oldest first, in one currency), the market cap and price in that currency, and the closes at its year-ends when the stored history has them.</summary>
public sealed record ValuationInput(
    Guid InstrumentId,
    string Sector,
    string Currency,
    IReadOnlyList<MarketFundamentalYear> Years,
    decimal? CapAccounts,
    decimal? PriceAccounts,
    IReadOnlyList<FunnelYearEndClose> Closes);
