using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>What the page says about the data behind a run: how old the stored accounts and prices it read were in each region, the regions it ranks (resolved here, never guessed by the page) and the parameters its sentences quote.</summary>
public sealed record FunnelRunDataDto(
    IReadOnlyDictionary<string, RegionAsOf> FundamentalsAsOf,
    IReadOnlyDictionary<string, RegionAsOf> PricesAsOf,
    IReadOnlyList<string> RankedRegions,
    FunnelQuotedParametersDto Parameters);
