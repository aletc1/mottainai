namespace Mottainai.Web.Application.Market;

/// <summary>A market cap in euros, the unit the ranking's threshold is stated in.</summary>
public static class MarketCaps
{
    /// <summary>
    /// Converts a market cap quoted in <paramref name="currency"/> with the latest ECB rate (units of the currency per euro). Null when there is no cap, no currency or no rate for it: a currency
    /// without an ECB rate is "unknown", never guessed, and the stock is kept out of a threshold it cannot be tested against.
    /// </summary>
    public static decimal? ToEur(decimal? cap, string? currency, Func<string, decimal?> ratePerEur)
    {
        if (cap is not { } value || string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        if (currency.Equals("EUR", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        return ratePerEur(currency.ToUpperInvariant()) is { } rate and > 0 ? Math.Round(value / rate, 2, MidpointRounding.AwayFromZero) : null;
    }
}
