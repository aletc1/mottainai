namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The valuation range ("rango de valoración") of a company: three scenarios from fixed rules, never a target price. When there is none, <c>Reason</c> says why (<c>negative-eps</c>, <c>no-eps</c>,
/// <c>few-eps-years</c>, <c>growth-unmeasurable</c>, <c>no-price</c>, <c>fx</c>). All figures are in the currency of the accounts; <c>PeSource</c> is <c>own</c> when the exit price-to-earnings comes from the company's own
/// history and <c>sector</c> when it comes from the sector's current one. <c>PriceReturn</c> is the yearly return that takes today's price to the base scenario's undiscounted value, <c>ImpliedReturn</c> that plus the dividend yield (the price return alone when the yield is unknown); <c>Position</c> is where today's price sits: <c>belowPessimistic</c>, <c>withinRange</c> or <c>aboveOptimistic</c>.
/// </summary>
public sealed record ValuationRange(
    string? Reason,
    string Currency,
    decimal? Eps,
    string? EpsBasis,
    int? EpsYears,
    string? PeSource,
    ValuationScenario? Pessimistic,
    ValuationScenario? Base,
    ValuationScenario? Optimistic,
    decimal? Price,
    decimal? PriceReturn,
    decimal? ImpliedReturn,
    decimal? DividendYield,
    string? Position)
{
    public bool Available => Reason is null;

    public static ValuationRange None(string reason, string currency) => new(reason, currency, null, null, null, null, null, null, null, null, null, null, null, null);
}
