namespace Mottainai.Web.Domain.Market;

/// <summary>The basis of a return: with dividends reinvested (adjusted close) or the price alone.</summary>
public enum ReturnBasis
{
    TotalReturn,
    PriceOnly,
}
