using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>ECB euro reference rates (units of a currency per 1 EUR) by day. A day without a rate (weekend, holiday) uses the last one before it. EUR is always 1.</summary>
public sealed class FxTable
{
    private readonly Dictionary<string, (DateOnly Date, decimal Rate)[]> _rates;

    public FxTable(IEnumerable<FxRate> rates) =>
        _rates = rates.GroupBy(r => r.Currency, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.RateDate).Select(r => (r.RateDate, r.EurRate)).ToArray(), StringComparer.OrdinalIgnoreCase);

    public decimal? RateOn(string currency, DateOnly date)
    {
        if (string.Equals(currency, "EUR", StringComparison.OrdinalIgnoreCase))
        {
            return 1m;
        }

        if (!_rates.TryGetValue(currency, out var series))
        {
            return null;
        }

        // Binary search for the last rate on or before the date.
        int low = 0, high = series.Length - 1, found = -1;
        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (series[mid].Date <= date)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return found < 0 ? null : series[found].Rate;
    }

    /// <summary>The value in another currency at that day's rates, or <c>null</c> when either currency has no rate then.</summary>
    public decimal? Convert(decimal value, string from, string to, DateOnly date)
    {
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var rateFrom = RateOn(from, date);
        var rateTo = RateOn(to, date);

        return rateFrom is > 0 && rateTo is > 0 ? value / rateFrom.Value * rateTo.Value : null;
    }
}
