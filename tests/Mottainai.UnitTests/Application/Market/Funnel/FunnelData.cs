using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Funnel;

/// <summary>Synthetic companies for the screen: a healthy one that passes every rule, and the ways to break one rule at a time.</summary>
internal static class FunnelData
{
    /// <summary>A Monday, the day of a real run.</summary>
    public static readonly DateTimeOffset AsOf = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    public static FunnelParameters Parameters { get; } = new() { MinPeers = 2 };

    public static FxTable NoRates { get; } = new([]);

    public static FxTable Rates(string currency, decimal perEuro) =>
        new([new FxRate { RateDate = new DateOnly(2020, 1, 1), Currency = currency, EurRate = perEuro, Source = "test" }]);

    /// <summary>A fiscal year of a healthy company: operating income 100 on assets of 1,000, free cash flow 80, net debt 50 on an EBITDA of 150, 100 shares and earnings of 1 a share.</summary>
    public static MarketFundamentalYear Year(int fiscalYear, Action<MarketFundamentalYear>? tweak = null)
    {
        var y = new MarketFundamentalYear
        {
            FiscalYear = fiscalYear,
            PeriodEnd = new DateOnly(fiscalYear, 12, 31),
            Currency = "EUR",
            Source = "yahoo-fundamentals",
            FetchedAt = AsOf.AddDays(-30),
            LastConfirmedAt = AsOf.AddDays(-30),
        };
        y.SetFigure(FundamentalFigures.OperatingIncome, 100m);
        y.SetFigure(FundamentalFigures.TotalAssets, 1000m);
        y.SetFigure(FundamentalFigures.FreeCashFlow, 80m);
        y.SetFigure(FundamentalFigures.Ebitda, 150m);
        y.SetFigure(FundamentalFigures.TotalDebt, 100m);
        y.SetFigure(FundamentalFigures.Cash, 50m);
        y.SetFigure(FundamentalFigures.SharesOutstanding, 100m);
        y.SetFigure(FundamentalFigures.NetIncome, 100m);
        y.SetFigure(FundamentalFigures.EpsDiluted, 1m + (fiscalYear - 2022) * 0.1m);
        y.SetFigure(FundamentalFigures.DividendsPaid, -20m);
        tweak?.Invoke(y);

        return y;
    }

    public static List<MarketFundamentalYear> Years(int count = 4, Action<MarketFundamentalYear>? tweak = null) =>
        [.. Enumerable.Range(2026 - count, count).Select(fy => Year(fy, tweak))];

    /// <summary>A company that passes every rule with a market cap of one billion euros and a price of 10, quoted yesterday.</summary>
    public static FunnelCompany Company(string key, string sector = "industrials", string? industry = null, IReadOnlyList<MarketFundamentalYear>? years = null) =>
        new(
            Guid.CreateVersion7(),
            key,
            true,
            "Common Stock",
            true,
            null,
            HomeRegion.Europe,
            "DE",
            sector,
            industry,
            ClassificationOrigin.Yahoo,
            null,
            1_000_000_000m,
            1_000_000_000m,
            "EUR",
            AsOf.AddDays(-1),
            10m,
            AsOf.AddDays(-1),
            years ?? Years());

    public static IReadOnlyDictionary<string, FunnelEvaluation> Run(IReadOnlyList<FunnelCompany> companies, FunnelParameters? p = null, FxTable? fx = null,
        IReadOnlyDictionary<Guid, IReadOnlyList<FunnelYearEndClose>>? closes = null)
    {
        p ??= Parameters;
        var screen = FunnelEngine.Screen(companies, p, AsOf);

        return FunnelEngine.Complete(screen, closes ?? new Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>>(), p, fx ?? NoRates).ToDictionary(e => e.Key, StringComparer.Ordinal);
    }

    public static FunnelEvaluation RunOne(FunnelCompany company, FunnelParameters? p = null, FxTable? fx = null) => Run([company], p, fx)[company.Key];
}
