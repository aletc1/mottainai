using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>One row of <c>Market:HomeMarkets:{MIC}</c>: what is set replaces the default of that MIC; a MIC the defaults do not know is added.</summary>
public sealed class HomeMarketOptions
{
    public HomeRegion? Region { get; set; }

    public string[]? ExchCodes { get; set; }

    public string? Suffix { get; set; }
}
