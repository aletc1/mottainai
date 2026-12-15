using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// Everything the checks of one stock read, as plain values read from stored tables (the engine reads nothing else). <c>Years</c> are the current accounts, one row per fiscal year in order of source preference (the same call the funnel makes);
/// <c>MarketCap</c> (in its own currency) comes from the snapshot, for the initial screen. <c>Price</c> is the newest of the stored quote and the snapshot's price, in <c>PriceCurrency</c>. <c>FigureFlags</c> are the flags of the latest year's figure notes (<c>derived</c>, <c>inferred</c>…), by figure name.
/// </summary>
public sealed record CheckInput(
    Guid InstrumentId,
    string Key,
    HomeRegion? Region,
    bool RegionRanked,
    string? SectorKey,
    string? IndustryKey,
    ClassificationOrigin? ClassificationOrigin,
    IReadOnlyList<MarketFundamentalYear> Years,
    decimal? Price,
    string? PriceCurrency,
    DateTimeOffset? PriceAt,
    CheckFunnel? Funnel,
    IReadOnlyList<Funnel.FunnelYearEndClose> Closes,
    CheckRisk? Risk,
    CheckMoves? Moves,
    RegionVolatility? RegionVolatility,
    CheckReference? Reference,
    IReadOnlyDictionary<string, IReadOnlyList<string>> FigureFlags,
    decimal? MarketCap = null,
    string? MarketCapCurrency = null);
