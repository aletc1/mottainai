namespace Mottainai.Web.Application.Market.Checks;

/// <summary>What one criterion of the initial screen says about a stock. A criterion without data is never met, and one that does not apply (banks and insurers on cash flow, debt and margins) is counted apart.</summary>
public enum ScreenOutcome
{
    Met,
    NotMet,
    NoData,
    NotApplicable,
}
