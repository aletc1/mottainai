using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using static Mottainai.UnitTests.Application.Market.Funnel.FunnelData;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class FunnelScoreTests
{
    /// <summary>A company whose operating income, and so its quality, is the given number on assets of 1,000.</summary>
    private static FunnelCompany WithQuality(string key, decimal operatingIncome, string sector = "industrials", decimal fcf = 80m) =>
        Company(key, sector, years: Years(4, y =>
        {
            y.SetFigure(FundamentalFigures.OperatingIncome, operatingIncome);
            y.SetFigure(FundamentalFigures.FreeCashFlow, fcf);
        }));

    [Fact]
    public void TheScoreIsTheSumOfTheQualityAndThePricePercentiles_AndTheRankFollowsIt()
    {
        var result = Run([WithQuality("low", 50m), WithQuality("mid", 100m), WithQuality("high", 150m)]);

        // Same price metrics for all (same FCF, cap and EBITDA): every price percentile is 50, so quality alone orders them.
        result["high"].QualityPct.ShouldBe(100m);
        result["low"].QualityPct.ShouldBe(0m);
        result["high"].PricePct.ShouldBe(50m);
        result["high"].Score.ShouldBe(75m);
        result["low"].Score.ShouldBe(25m);
        result.Values.OrderBy(e => e.GlobalRank).Select(e => e.Key).ShouldBe(["high", "mid", "low"]);
    }

    [Fact]
    public void TheWeightsAreParameters()
    {
        var result = Run([WithQuality("low", 50m, fcf: 200m), WithQuality("high", 150m, fcf: 20m)], Parameters with { QualityWeight = 3m, PriceWeight = 1m });

        // "high" has the better quality and the worse price: with quality weighted three to one it still wins.
        // The price percentile is the mean of the yield (0 for "high") and the EV/EBITDA (a tie, 50): 25.
        result["high"].Score.ShouldBe(81.25m); // (3 × 100 + 1 × 25) / 4
        result["low"].Score.ShouldBe(18.75m); // (3 × 0 + 1 × 75) / 4
        result["high"].GlobalRank.ShouldBe(1);
    }

    [Fact]
    public void WhenTheScoresTie_TheSteadierFreeCashFlowWins_ThenTheKey()
    {
        // The same percentiles for all three; "b" has an erratic free cash flow, "a" and "c" a flat one.
        var erratic = Company("b", years:
        [
            Year(2022, y => y.SetFigure(FundamentalFigures.FreeCashFlow, 10m)),
            Year(2023, y => y.SetFigure(FundamentalFigures.FreeCashFlow, 150m)),
            Year(2024, y => y.SetFigure(FundamentalFigures.FreeCashFlow, 20m)),
            Year(2025, y => y.SetFigure(FundamentalFigures.FreeCashFlow, 80m)),
        ]);

        var result = Run([Company("c"), erratic, Company("a")], Parameters with { MinPeers = 100 });

        result.Values.Select(e => e.Score).Distinct().Count().ShouldBe(1);
        result.Values.OrderBy(e => e.GlobalRank).Select(e => e.Key).ShouldBe(["a", "c", "b"]);
    }

    [Fact]
    public void ASectorWithFewerThanMinPeers_UsesTheNextLevel_AndTheEvaluationSaysSo()
    {
        var result = Run([WithQuality("a", 100m, "technology"), WithQuality("b", 120m, "industrials"), WithQuality("c", 140m, "industrials")], Parameters with { MinPeers = 2 });

        result["a"].PeerLevel.ShouldBe("all");
        result["b"].PeerLevel.ShouldBe("sector");
    }

    [Fact]
    public void TheSameCompaniesInAnyOrder_GiveTheSameResult()
    {
        var companies = Enumerable.Range(0, 40).Select(i => WithQuality($"co-{i:00}", 60m + i % 9 * 10m, i % 3 == 0 ? "technology" : "industrials", 50m + i % 5 * 10m)).ToList();

        var forward = Run(companies);
        var reversed = Run([.. companies.AsEnumerable().Reverse()]);
        var shuffled = Run([.. companies.OrderBy(c => c.Key.GetHashCode() * 31 + c.Key.Length)]);

        foreach (var key in forward.Keys)
        {
            // The metrics hold dictionaries, which a record compares by reference: everything else is compared by value.
            (reversed[key] with { Metrics = null }).ShouldBe(forward[key] with { Metrics = null }, key);
            (shuffled[key] with { Metrics = null }).ShouldBe(forward[key] with { Metrics = null }, key);
        }

        forward.Values.Where(e => e.Scored).Select(e => e.GlobalRank!.Value).Order().ShouldBe(Enumerable.Range(1, forward.Values.Count(e => e.Scored)));
    }

    [Fact]
    public void ThePastPerformanceOfThePrice_NeverEntersTheScore()
    {
        var a = Company("a");
        var b = Company("b");
        var withHistory = new Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>> { [a.InstrumentId] = [new FunnelYearEndClose(2025, new DateOnly(2025, 12, 31), 1m, "EUR"), new FunnelYearEndClose(2024, new DateOnly(2024, 12, 31), 1m, "EUR")] };

        var plain = Run([a, b]);
        var with = Run([a, b], closes: withHistory);

        with["a"].Score.ShouldBe(plain["a"].Score);
        with["a"].GlobalRank.ShouldBe(plain["a"].GlobalRank);
    }

    [Fact]
    public void ADroppedCompany_HasNoRank_AndNoScore()
    {
        var result = Run([Company("ok"), Company("small") with { MarketCapEur = 1m }]);

        result["small"].GlobalRank.ShouldBeNull();
        result["small"].Score.ShouldBeNull();
        result["small"].Scored.ShouldBeFalse();
    }
}
