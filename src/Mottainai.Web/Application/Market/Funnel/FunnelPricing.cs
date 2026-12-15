namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>Prices a stock in the currency of its accounts. Shared by the weekly screen and by the checks, so both read the same cap and price.</summary>
public static class FunnelPricing
{
    /// <summary>The market cap and the price in the currency of the accounts, at the ECB rate of the price's date; null when either currency has no rate.</summary>
    public static (decimal? Cap, decimal? Price) InAccountsCurrency(FunnelCompany c, string accountsCurrency, FxTable fx)
    {
        var date = DateOnly.FromDateTime((c.PriceAt ?? c.MarketCapAt ?? DateTimeOffset.MinValue).UtcDateTime);
        var quote = c.MarketCapCurrency;
        decimal? cap = c.MarketCap is { } mc && quote is not null ? fx.Convert(mc, quote, accountsCurrency, date) : c.MarketCapEur is { } eur ? fx.Convert(eur, "EUR", accountsCurrency, date) : null;
        decimal? price = c.Price is { } pr && quote is not null ? fx.Convert(pr, quote, accountsCurrency, date) : null;

        return (cap, price);
    }
}
