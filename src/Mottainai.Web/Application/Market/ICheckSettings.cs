using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.Web.Application.Market;

/// <summary>The thresholds of the warning checks as configured (<c>Market:Checks</c>): what a handler needs to show them or to write "Before you place an order".</summary>
public interface ICheckSettings
{
    CheckParameters Parameters { get; }
}
