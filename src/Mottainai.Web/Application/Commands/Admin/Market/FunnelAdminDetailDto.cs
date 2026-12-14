using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>
/// A run for the administrator: the parameters it ran with and whether they differ from the previous run's, how old the data behind it was, how many companies stopped at each stage in each region, why the ones dropped
/// for a rule or for data did (the coverage to fix), and the top of each region.
/// </summary>
public sealed record FunnelAdminDetailDto(
    Guid Id,
    DateTimeOffset AsOf,
    int ParamsVersion,
    string ParamsHash,
    bool ParamsChanged,
    FunnelParameters Parameters,
    IReadOnlyDictionary<string, RegionAsOf> FundamentalsAsOf,
    IReadOnlyDictionary<string, RegionAsOf> PricesAsOf,
    FunnelCounts Counts,
    IReadOnlyList<FunnelTopDto> Top);
