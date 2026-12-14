using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market;

public sealed class MarketSettings(IOptions<MarketOptions> options) : IMarketSettings
{
    public bool AllowPersonalUseSources => options.Value.AllowPersonalUseSources;

    public int IsinLookupsPerDay => options.Value.IsinLookupsPerDay;

    public decimal FundamentalsMinMarketCapEur => options.Value.Fundamentals.MinMarketCapEur;

    public IReadOnlyDictionary<string, HomeMarket> HomeMarketTable() => options.Value.HomeMarketTable();
}
