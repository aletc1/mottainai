using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using static Mottainai.UnitTests.Application.Market.Funnel.FunnelData;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class ValuationTests
{
    /// <summary>A company with the given earnings per share for 2022…2025 (net income, shares and everything else healthy) and a price of 10.</summary>
    private static FunnelCompany WithEps(string key, params decimal?[] eps) =>
        Company(key, years: [.. eps.Select((v, i) => Year(2026 - eps.Length + i, y =>
        {
            y.SetFigure(FundamentalFigures.EpsDiluted, v);
            if (v is null)
            {
                y.SetFigure(FundamentalFigures.NetIncome, null); // no earnings at all, not even net income over shares
            }
        }))]);

    private static ValuationRange Range(FunnelCompany company, FunnelParameters? p = null, IReadOnlyList<FunnelYearEndClose>? closes = null, params FunnelCompany[] others) =>
        Run([company, .. others], p, closes: closes is null ? null : new Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>> { [company.InstrumentId] = closes })[company.Key].Valuation!;

    [Fact]
    public void NegativeOrMissingEarnings_OrTooFewYears_GiveNoRange_WithTheReason()
    {
        Range(WithEps("a", 1m, 1m, 1m, -0.5m)).Reason.ShouldBe("negative-eps");
        Range(WithEps("b", 1m, 1m, 1m, 0m)).Reason.ShouldBe("negative-eps");
        Range(WithEps("c", 1m, 1m, 1m, null)).Reason.ShouldBe("no-eps");
        Range(WithEps("d", null, null, 1m, 1m)).Reason.ShouldBe("few-eps-years");
        Range(WithEps("e", 1m, 1m, 1m, 1m)).Base!.Growth.ShouldBe(0m); // flat earnings are a growth of zero, not a missing one
    }

    [Fact]
    public void WhenTheEarlyYearsAreLosses_TheGrowthStartsAtTheFirstPositiveYearTwoOrMoreBack()
    {
        // 2022 is a loss; the first positive year at least two years back is 2023 (1.0 to 1.21 over two years: 10 % a year).
        var range = Range(WithEps("a", -1m, 1m, 1.1m, 1.21m));

        range.Reason.ShouldBeNull();
        range.Base!.Growth.ShouldBe(0.1m);
    }

    [Fact]
    public void WithNoPositiveYearTwoYearsBack_TheGrowthCannotBeMeasured()
    {
        Range(WithEps("a", -1m, -1m, 0.5m, 1m)).Reason.ShouldBe("growth-unmeasurable");
    }

    [Fact]
    public void TheGrowthIsClampedBetweenMinusFiveAndPlusTwelvePercent_AndTheScenariosSpreadFivePoints()
    {
        var fast = Range(WithEps("a", 1m, 2m, 4m, 8m)); // 100 % a year
        (fast.Pessimistic!.Growth, fast.Base!.Growth, fast.Optimistic!.Growth).ShouldBe((0.07m, 0.12m, 0.17m));

        var slump = Range(WithEps("b", 8m, 4m, 2m, 1m)); // -50 % a year
        slump.Base!.Growth.ShouldBe(-0.05m);
        slump.Pessimistic!.Growth.ShouldBe(-0.10m); // the floor of the pessimistic case
        slump.Optimistic!.Growth.ShouldBe(0m);
    }

    [Fact]
    public void ThePessimisticGrowthIsNeverBelowMinusTenPercent()
    {
        Range(WithEps("a", 8m, 4m, 2m, 1m)).Pessimistic!.Growth.ShouldBe(-0.10m);
    }

    [Fact]
    public void WithNoHistoryOfItsOwn_TheExitMultipleIsTheSectorsCurrentPriceToEarnings()
    {
        // Four companies in the sector with earnings of 1 and a price of 10: a current P/E of 10 for all, so the three exit multiples are 10.
        var peers = Enumerable.Range(1, 3).Select(i => WithEps($"p{i}", 1m, 1m, 1m, 1m)).ToArray();

        var range = Range(WithEps("a", 0.8m, 0.9m, 0.95m, 1m), others: peers);

        range.PeSource.ShouldBe("sector");
        (range.Pessimistic!.ExitPe, range.Base!.ExitPe, range.Optimistic!.ExitPe).ShouldBe((10m, 10m, 10m));
    }

    [Fact]
    public void WithThreeYearEndCloses_TheExitMultiplesAreTheCompanysOwnQuartiles_CappedBySectorMedianTimesOnePointFive()
    {
        // Earnings 1.0, 1.1, 1.2, 1.3 for 2022…2025 and closes that give P/E 10, 20, 30, 40: P25 17.5, median 25, P75 32.5.
        var company = WithEps("a", 1.0m, 1.1m, 1.2m, 1.3m);
        var closes = new[] { Close(2022, 10m), Close(2023, 22m), Close(2024, 36m), Close(2025, 52m) };
        var peers = Enumerable.Range(1, 3).Select(i => WithEps($"p{i}", 1m, 1m, 1m, 1m)).ToArray();

        var range = Range(company, Parameters with { ExitPeSectorCap = 100m }, closes, peers);
        range.PeSource.ShouldBe("own");
        (range.Pessimistic!.ExitPe, range.Base!.ExitPe, range.Optimistic!.ExitPe).ShouldBe((17.5m, 25m, 32.5m));

        // The sector's median P/E is 10 (the peers) or 7.6923 (the company itself at 10 / 1.3): the sector median of the four is 10; capped at 1.5 times it.
        var capped = Range(company, Parameters with { ExitPeSectorCap = 1.5m }, closes, peers);
        capped.Base!.ExitPe.ShouldBeLessThanOrEqualTo(15m);
        capped.Optimistic!.ExitPe.ShouldBe(capped.Base.ExitPe);
    }

    [Fact]
    public void TwoYearEndCloses_AreNotEnoughForAnHistoryOfItsOwn()
    {
        var company = WithEps("a", 1.0m, 1.1m, 1.2m, 1.3m);

        Range(company, closes: [Close(2024, 36m), Close(2025, 52m)]).PeSource.ShouldBe("sector");
    }

    [Fact]
    public void TheValuesAreDiscountedAtNinePercentOverFiveYears_AndTheImpliedReturnIsNot()
    {
        // Earnings 1.0 → 1.3 over three years, growth 9.1393 %. With peers at a P/E of 10 the base scenario is EPS × 1.0914^5 × 10, discounted by 1.09^5.
        var peers = Enumerable.Range(1, 3).Select(i => WithEps($"p{i}", 1m, 1m, 1m, 1m)).ToArray();

        var range = Range(WithEps("a", 1.0m, 1.1m, 1.2m, 1.3m), others: peers);

        var growth = range.Base!.Growth;
        growth.ShouldBe(0.091393m, 0.000001m);
        range.Base.EpsAtEnd.ShouldBe(Math.Round(1.3m * DecimalMath.IntPow(1m + growth, 5), 6));
        range.Base.Value.ShouldBe(Math.Round(range.Base.EpsAtEnd * 10m / DecimalMath.IntPow(1.09m, 5), 4));

        // The return that takes the price to the undiscounted base value five years on. The company trades at 7.7 times earnings and the sector median is 10, so it includes a re-rating on top of the growth.
        var undiscounted = range.Base.EpsAtEnd * range.Base.ExitPe;
        range.PriceReturn!.Value.ShouldBe(DecimalMath.Root(undiscounted / 10m, 5)!.Value - 1m, 0.000001m);
        range.PriceReturn.Value.ShouldBeGreaterThan(growth);
        range.ImpliedReturn.ShouldBe(range.PriceReturn!.Value + range.DividendYield!.Value);
    }

    [Fact]
    public void ThePriceIsPlacedAgainstTheRange()
    {
        var peers = Enumerable.Range(1, 3).Select(i => WithEps($"p{i}", 1m, 1m, 1m, 1m)).ToArray();
        var company = WithEps("a", 1.0m, 1.1m, 1.2m, 1.3m);

        Range(company with { Price = 0.5m }, others: peers).Position.ShouldBe("belowPessimistic");
        Range(company with { Price = 1000m }, others: peers).Position.ShouldBe("aboveOptimistic");
        Range(company with { Price = 10m }, others: peers).Position.ShouldNotBe("aboveOptimistic");
    }

    [Fact]
    public void EarningsPerShareAreNetIncomeOverShares_WhenTheDilutedFigureIsMissing_AndTheBasisSaysSo()
    {
        var years = Years(4, y =>
        {
            y.SetFigure(FundamentalFigures.EpsDiluted, null);
            y.SetFigure(FundamentalFigures.NetIncome, 150m);
            y.SetFigure(FundamentalFigures.SharesOutstanding, 100m);
        });

        var range = Range(Company("a", years: years));

        range.Eps.ShouldBe(1.5m);
        range.EpsBasis.ShouldBe("net-income-per-share-outstanding");
    }

    [Fact]
    public void ACompanyThatFailsAFilter_StillGetsItsRange()
    {
        var years = Years(4, y => y.SetFigure(FundamentalFigures.FreeCashFlow, -1m));
        var company = Company("a", years: years);

        var evaluation = Run([company, WithEps("p1", 1m, 1m, 1m, 1m)])["a"];

        evaluation.Stage.ShouldBe(2);
        evaluation.Valuation.ShouldNotBeNull();
    }

    private static FunnelYearEndClose Close(int year, decimal close) => new(year, new DateOnly(year, 12, 30), close, "EUR");
}
