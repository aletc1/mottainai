using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.Web.Infrastructure.Market;

public sealed class CheckSettings(IOptions<MarketOptions> options) : ICheckSettings
{
    public CheckParameters Parameters => options.Value.Checks;
}
