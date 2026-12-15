using Mottainai.UnitTests.Application.Market.Funnel;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Checks;

/// <summary>Synthetic stocks for the checks: a healthy one with five years of accounts, a weekly run that ranked it, a price of yesterday, ten years of risk figures, and the ways to break one check at a time.</summary>
internal static class CheckData
{
    /// <summary>A Tuesday evening, when the nightly run happens.</summary>
    public static readonly DateTimeOffset AsOf = new(2026, 12, 15, 22, 30, 0, TimeSpan.Zero);

    public static CheckParameters Parameters { get; } = new();

    public static FxTable NoRates => FunnelData.NoRates;

    public static List<MarketFundamentalYear> Years(int count = 5, Action<MarketFundamentalYear>? tweak = null) =>
        FunnelData.Years(count, y =>
        {
            y.SetFigure(FundamentalFigures.Revenue, 1000m);
            // Official accounts by default (filed two months after the year ended): a Yahoo year adds notes and is aged from its period end.
            y.Source = "sec";
            y.FiledOn = y.PeriodEnd.AddDays(60);
            tweak?.Invoke(y);
        });

    public static ValuationRange Range(decimal baseValue = 12m, decimal optimistic = 15m) =>
        new(null, "EUR", 1.3m, "reported", 5, "own", new ValuationScenario(0.02m, 10m, 1.4m, 9m), new ValuationScenario(0.07m, 15m, 1.8m, baseValue), new ValuationScenario(0.12m, 20m, 2.3m, optimistic), 10m, 0.2m, 0.22m, 0.02m, "withinRange");

    public static CheckFunnel Ranked(ValuationRange? range = null, decimal? quality = 70m, int stage = 5) =>
        new(Guid.CreateVersion7(), AsOf.AddDays(-1), stage, null, quality, "sector", range ?? Range(), 5);

    /// <summary>A healthy, ranked stock: every check that can be computed is Ok or informative.</summary>
    public static CheckInput Input(Action<Mutable>? tweak = null)
    {
        var m = new Mutable();
        tweak?.Invoke(m);

        return new CheckInput(
            Guid.CreateVersion7(), "stock-1", m.Region, m.RegionRanked, m.Sector, m.Industry, m.Origin, m.Years, m.Price, m.PriceCurrency, m.PriceAt, m.Funnel, m.Closes, m.Risk, m.Moves, m.RegionVolatility, m.Reference, m.Flags);
    }

    public static CheckResult Check(CheckInput input, string key, CheckParameters? p = null, FxTable? fx = null) =>
        CheckEngine.Evaluate(input, p ?? Parameters, fx ?? NoRates, AsOf).Single(r => r.Key == key);

    public static CheckLevel Level(CheckInput input, string key, CheckParameters? p = null, FxTable? fx = null) => Check(input, key, p, fx).Level;

    public sealed class Mutable
    {
        public HomeRegion? Region { get; set; } = HomeRegion.Europe;

        public bool RegionRanked { get; set; } = true;

        public string? Sector { get; set; } = "industrials";

        public string? Industry { get; set; }

        public ClassificationOrigin? Origin { get; set; } = ClassificationOrigin.Sic;

        public List<MarketFundamentalYear> Years { get; set; } = CheckData.Years();

        public decimal? Price { get; set; } = 10m;

        public string? PriceCurrency { get; set; } = "EUR";

        public DateTimeOffset? PriceAt { get; set; } = AsOf.AddHours(-1);

        public CheckFunnel? Funnel { get; set; } = CheckData.Ranked();

        public IReadOnlyList<FunnelYearEndClose> Closes { get; set; } = [.. Enumerable.Range(2021, 5).Select(fy => new FunnelYearEndClose(fy, new DateOnly(fy, 12, 30), 10m, "EUR"))];

        public CheckRisk? Risk { get; set; } = new(new DateOnly(2026, 12, 15), 10m, 0.25m, -0.26m);

        public CheckMoves? Moves { get; set; } = new(new DateOnly(2026, 12, 15), 105m, new DateOnly(2025, 12, 15), 100m);

        public RegionVolatility? RegionVolatility { get; set; } = new(0.25m, 200);

        public CheckReference? Reference { get; set; }

        public IReadOnlyDictionary<string, IReadOnlyList<string>> Flags { get; set; } = new Dictionary<string, IReadOnlyList<string>>();
    }
}
