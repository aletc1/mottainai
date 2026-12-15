using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What every stock's checks share: the latest weekly run (and the parameters it ran with, for the regions it ranks and its horizon), the ECB rates, the risk-free reference and the median volatility of each region.</summary>
public sealed record CheckContext(
    MarketFunnelRun? FunnelRun,
    FunnelParameters FunnelParameters,
    FxTable Fx,
    CheckReference? Reference,
    IReadOnlyDictionary<HomeRegion, RegionVolatility> Volatility);
