using System.Text.Json;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// Yahoo's fundamentals time series and quoteSummary, read into <see cref="FundamentalsYear"/>s and a <see cref="FundamentalsSnapshot"/>. Pure: it fails with a technical code
/// (<c>schema-changed</c>, <c>not-found</c>) and never carries Yahoo's text. A figure Yahoo does not give is missing, never zero: INV-4 measured that <c>TotalRevenue</c>, <c>EBITDA</c>,
/// <c>DilutedEPS</c> and <c>DilutedAverageShares</c> come back as an empty entry on every symbol tried, and that no more than four annual years are ever returned.
/// </summary>
public static class YahooFundamentalsParser
{
    private const string Source = MarketSources.YahooFundamentals;

    /// <summary>Yahoo's time series type (without the <c>annual</c> prefix) for each figure.</summary>
    public static readonly IReadOnlyDictionary<string, string> TypeOf = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [FundamentalFigures.Revenue] = "TotalRevenue",
        [FundamentalFigures.GrossProfit] = "GrossProfit",
        [FundamentalFigures.OperatingIncome] = "OperatingIncome",
        [FundamentalFigures.Ebitda] = "EBITDA",
        [FundamentalFigures.DepreciationAmortization] = "ReconciledDepreciation",
        [FundamentalFigures.NetIncome] = "NetIncome",
        [FundamentalFigures.EpsDiluted] = "DilutedEPS",
        [FundamentalFigures.OperatingCashFlow] = "OperatingCashFlow",
        [FundamentalFigures.Capex] = "CapitalExpenditure",
        [FundamentalFigures.FreeCashFlow] = "FreeCashFlow",
        [FundamentalFigures.TotalDebt] = "TotalDebt",
        [FundamentalFigures.LeaseObligations] = "CapitalLeaseObligations",
        [FundamentalFigures.Cash] = "CashAndCashEquivalents",
        [FundamentalFigures.NetDebt] = "NetDebt",
        [FundamentalFigures.DilutedShares] = "DilutedAverageShares",
        [FundamentalFigures.SharesOutstanding] = "OrdinarySharesNumber",
        [FundamentalFigures.DividendsPaid] = "CashDividendsPaid",
        [FundamentalFigures.TotalAssets] = "TotalAssets",
        [FundamentalFigures.Equity] = "StockholdersEquity",
        [FundamentalFigures.InterestExpense] = "InterestExpense",
        // INV-7b: the names Yahoo uses for these two are not measured yet (docs/market-data.md): a name it does not know comes back as an empty entry, which is a missing figure.
        [FundamentalFigures.PretaxIncome] = "PretaxIncome",
        [FundamentalFigures.IncomeTaxExpense] = "TaxProvision",
    };

    private static readonly string[] MinorUnits = ["GBp", "GBX", "ZAc", "ILA"];

    public static IEnumerable<string> AnnualTypes() => TypeOf.Values.Select(t => "annual" + t);

    public static IReadOnlyList<FundamentalsYear> ParseSeries(JsonDocument document)
    {
        var timeseries = document.RootElement.Get("timeseries") ?? throw new MarketSourceException(Source, "schema-changed");
        if (timeseries.Get("error") is { ValueKind: JsonValueKind.Object } error)
        {
            throw new MarketSourceException(Source, error.Get("code").Text() == "Not Found" ? "not-found" : "schema-changed");
        }

        var byFigure = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (figure, type) in TypeOf)
        {
            byFigure["annual" + type] = figure;
        }

        // fiscal year -> figure -> (as-of date, value); the currency of each year is the most frequent one among its money figures.
        var years = new SortedDictionary<int, Dictionary<string, (DateOnly Date, decimal Value)>>();
        var currencies = new Dictionary<int, Dictionary<string, int>>();
        foreach (var entry in timeseries.Get("result").Items())
        {
            if (entry.Get("meta").Get("type").At(0).Text() is not { } type || !byFigure.TryGetValue(type, out var figure))
            {
                continue;
            }

            foreach (var point in entry.Get(type).Items())
            {
                if (!DateOnly.TryParse(point.Get("asOfDate").Text(), System.Globalization.CultureInfo.InvariantCulture, out var date) || point.Get("reportedValue").Raw() is not { } value)
                {
                    continue;
                }

                var fiscalYear = FiscalYears.Of(date);
                if (!years.TryGetValue(fiscalYear, out var figures))
                {
                    years[fiscalYear] = figures = new Dictionary<string, (DateOnly, decimal)>(StringComparer.Ordinal);
                }

                if (!figures.TryGetValue(figure, out var current) || date > current.Date)
                {
                    figures[figure] = (date, value);
                }

                if (figure is not (FundamentalFigures.DilutedShares or FundamentalFigures.SharesOutstanding) && point.Get("currencyCode").Text() is { Length: 3 } code)
                {
                    currencies.TryAdd(fiscalYear, new Dictionary<string, int>(StringComparer.Ordinal));
                    currencies[fiscalYear][code] = currencies[fiscalYear].GetValueOrDefault(code) + 1;
                }
            }
        }

        return [.. years.Select(y => new FundamentalsYear(
            y.Value.Values.Max(v => v.Date),
            currencies.TryGetValue(y.Key, out var counts) ? counts.OrderByDescending(c => c.Value).First().Key : string.Empty,
            y.Value.ToDictionary(f => f.Key, f => f.Value.Value, StringComparer.Ordinal),
            DebtIncludesLeases: true)).Where(y => y.Currency.Length == 3)];
    }

    public static FundamentalsSnapshot ParseSummary(JsonDocument document)
    {
        var result = document.RootElement.Get("quoteSummary").Get("result").At(0);
        if (result is null)
        {
            return new FundamentalsSnapshot(null, null, null, null, null, null, null, null, null);
        }

        var price = result.Get("price");
        var detail = result.Get("summaryDetail");
        var statistics = result.Get("defaultKeyStatistics");
        var currency = price.Get("currency").Text() ?? detail.Get("currency").Text();
        var cap = price.Get("marketCap").Raw() ?? detail.Get("marketCap").Raw();
        (cap, currency) = ToMajorUnit(cap, currency, price.Get("regularMarketPrice").Raw(), statistics.Get("sharesOutstanding").Raw());

        return new FundamentalsSnapshot(
            cap,
            currency,
            statistics.Get("enterpriseValue").Raw(),
            detail.Get("trailingPE").Raw(),
            result.Get("financialData").Get("financialCurrency").Text(),
            statistics.Get("lastFiscalYearEnd").Get("raw").DateFromUnix(),
            result.Get("calendarEvents").Get("earnings").Get("earningsDate").At(0).Get("raw").DateFromUnix(),
            result.Get("assetProfile").Get("sector").Text(),
            result.Get("assetProfile").Get("industry").Text());
    }

    /// <summary>
    /// A quote in pence (or cents) comes with a market cap Yahoo is not consistent about: it is checked against price × shares, and the cap and its currency are returned in the major unit
    /// (pounds, rand, shekels). Without price and shares it is taken to be in the major unit already.
    /// </summary>
    public static (decimal? Cap, string? Currency) ToMajorUnit(decimal? cap, string? currency, decimal? price, decimal? shares)
    {
        if (currency is null || !MinorUnits.Contains(currency, StringComparer.Ordinal))
        {
            return (cap, currency);
        }

        var major = currency switch { "GBp" or "GBX" => "GBP", "ZAc" => "ZAR", _ => "ILS" };
        if (cap is { } value && price is { } p && shares is { } s && p * s > 0 && value / (p * s) is > 0.5m and < 2m)
        {
            cap = value / 100m;
        }

        return (cap, major);
    }
}
