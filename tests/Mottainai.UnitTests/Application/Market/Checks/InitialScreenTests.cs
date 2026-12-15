using Mottainai.UnitTests.Application.Market.Funnel;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using static Mottainai.UnitTests.Application.Market.Checks.CheckData;

namespace Mottainai.UnitTests.Application.Market.Checks;

/// <summary>The nine-criterion initial screen (INV-7b).</summary>
public class InitialScreenTests
{
    private static InitialScreenResult Screen(CheckInput input, FxTable? fx = null)
    {
        var results = CheckEngine.Evaluate(input, Parameters, fx ?? NoRates, AsOf);

        return InitialScreen.Evaluate(input, results, Parameters, fx ?? NoRates, AsOf);
    }

    private static ScreenOutcome Outcome(InitialScreenResult screen, string key) => screen.Lines.Single(l => l.Key == key).Outcome;

    private static CheckInput With(Action<MarketFundamentalYear> change)
    {
        var years = Years(5);
        change(years[^1]);

        return Input(m => m.Years = years);
    }

    [Fact]
    public void TheHealthyGrowingCompany_MeetsAllNineCriteria_InTheOrderThePageShowsThem()
    {
        var screen = Screen(Input());

        screen.Lines.Select(l => l.Key).ShouldBe(ScreenKeys.All);
        screen.Lines.ShouldAllBe(l => l.Outcome == ScreenOutcome.Met);
        (screen.Met, screen.NotMet, screen.NoData, screen.NotApplicable).ShouldBe((9, 0, 0, 0));
    }

    [Fact]
    public void TheFourCountsAlwaysAddUpToNine()
    {
        foreach (var input in new[]
        {
            Input(),
            Input(m => m.Years = []),
            Input(m => m.Price = null),
            Input(m =>
            {
                m.Sector = "financials";
                m.Industry = "banks";
            }),
            With(y => y.SetFigure(FundamentalFigures.Equity, -10m)),
        })
        {
            var screen = Screen(input);

            (screen.Met + screen.NotMet + screen.NoData + screen.NotApplicable).ShouldBe(9);
            screen.Lines.Count.ShouldBe(9);
        }
    }

    [Fact]
    public void WhatCannotBeJudged_IsNeverMet()
    {
        var screen = Screen(Input(m =>
        {
            m.Years = [];
            m.Price = null;
            m.PriceAt = null;
            m.MarketCap = null;
            m.MarketCapCurrency = null;
        }));

        screen.Met.ShouldBe(0);
        screen.NoData.ShouldBe(9);
        screen.Lines.Single(l => l.Key == ScreenKeys.MarketCap).Reason.ShouldBe("no-market-cap");
        screen.Lines.Single(l => l.Key == ScreenKeys.Roic).Reason.ShouldBe("no-accounts");
    }

    [Theory]
    [InlineData(5_000_000_000, ScreenOutcome.Met)]
    [InlineData(4_999_999_999, ScreenOutcome.NotMet)]
    public void TheMarketCapIsComparedWithTheFloorInDollars(long cap, ScreenOutcome expected) =>
        Outcome(Screen(Input(m => m.MarketCap = cap)), ScreenKeys.MarketCap).ShouldBe(expected);

    [Fact]
    public void ACapInAnotherCurrency_IsConvertedAtTheDaysRate_AndWithoutARateIsUnknown()
    {
        // 2 USD to the euro: 3 billion euros are 6 billion dollars; 2 billion are 4 billion.
        var rates = FunnelData.Rates("USD", 2m);
        Outcome(Screen(Input(m => (m.MarketCap, m.MarketCapCurrency) = (3_000_000_000m, "EUR")), rates), ScreenKeys.MarketCap).ShouldBe(ScreenOutcome.Met);
        Outcome(Screen(Input(m => (m.MarketCap, m.MarketCapCurrency) = (2_000_000_000m, "EUR")), rates), ScreenKeys.MarketCap).ShouldBe(ScreenOutcome.NotMet);

        var unknown = Screen(Input(m => (m.MarketCap, m.MarketCapCurrency) = (3_000_000_000m, "EUR")));
        unknown.Lines.Single(l => l.Key == ScreenKeys.MarketCap).Outcome.ShouldBe(ScreenOutcome.NoData);
        unknown.Lines.Single(l => l.Key == ScreenKeys.MarketCap).Reason.ShouldBe("no-fx");
    }

    [Theory]
    [InlineData(1300, ScreenOutcome.NotMet)] // 6.8 % a year: under the 8 % line
    [InlineData(1400, ScreenOutcome.Met)]
    public void TheRevenueGrowthCriterion_UsesItsOwnLine(int latestRevenue, ScreenOutcome expected) =>
        Outcome(Screen(With(y => y.SetFigure(FundamentalFigures.Revenue, latestRevenue))), ScreenKeys.RevenueCagr).ShouldBe(expected);

    [Fact]
    public void AGrowthThatTurnedNegative_IsNotMet_NotWithoutData()
    {
        var screen = Screen(With(y => y.SetFigure(FundamentalFigures.EpsDiluted, -0.1m)));

        screen.Lines.Single(l => l.Key == ScreenKeys.EpsCagr).Outcome.ShouldBe(ScreenOutcome.NotMet);
    }

    [Theory]
    [InlineData(3000, ScreenOutcome.NotMet)] // a ROIC of 3 %
    [InlineData(500, ScreenOutcome.Met)]
    public void TheRoicCriterion_NeedsFifteenPercent(int equity, ScreenOutcome expected)
    {
        var years = Years(5, y => y.SetFigure(FundamentalFigures.Equity, equity));

        Outcome(Screen(Input(m => m.Years = years)), ScreenKeys.Roic).ShouldBe(expected);
    }

    [Fact]
    public void TheRoicCriterion_SaysWhetherTheTaxIsAssumed()
    {
        var line = Screen(Input()).Lines.Single(l => l.Key == ScreenKeys.Roic);

        line.Labels["taxBasis"].ShouldBe("notional");
        line.Figures["threshold"].ShouldBe(0.15m);
    }

    [Theory]
    [InlineData(50, ScreenOutcome.NotMet)] // a net margin of 3.6 % and a return on equity of 10 %
    [InlineData(196, ScreenOutcome.Met)]
    public void TheNetMarginAndTheRoeCriteria_FollowNetIncome(int netIncome, ScreenOutcome expected)
    {
        var screen = Screen(With(y => y.SetFigure(FundamentalFigures.NetIncome, netIncome)));

        Outcome(screen, ScreenKeys.NetMargin).ShouldBe(expected);
        Outcome(screen, ScreenKeys.Roe).ShouldBe(expected);
    }

    [Fact]
    public void NetCashPasses_ADebtOverAnEbitdaThatIsNotPositiveFails_AndTwoTimesIsNotBelowTwo()
    {
        Outcome(Screen(With(y => y.SetFigure(FundamentalFigures.Cash, 500m))), ScreenKeys.NetDebtEbitda).ShouldBe(ScreenOutcome.Met);
        Outcome(Screen(With(y => y.SetFigure(FundamentalFigures.Ebitda, -10m))), ScreenKeys.NetDebtEbitda).ShouldBe(ScreenOutcome.NotMet);
        // Net debt 300 over an EBITDA of 150 is exactly 2.
        Outcome(Screen(With(y => y.SetFigure(FundamentalFigures.TotalDebt, 350m))), ScreenKeys.NetDebtEbitda).ShouldBe(ScreenOutcome.NotMet);
        Outcome(Screen(With(y => y.SetFigure(FundamentalFigures.TotalDebt, 340m))), ScreenKeys.NetDebtEbitda).ShouldBe(ScreenOutcome.Met);
    }

    [Theory]
    [InlineData(10, ScreenOutcome.Met)] // 7.7 times
    [InlineData(6.5, ScreenOutcome.Met)] // exactly 5 times
    [InlineData(6.4, ScreenOutcome.NotMet)]
    [InlineData(39, ScreenOutcome.Met)] // exactly 30 times
    [InlineData(40, ScreenOutcome.NotMet)]
    public void ThePriceToEarningsCriterion_IsAClosedBand(double price, ScreenOutcome expected) =>
        Outcome(Screen(Input(m => m.Price = (decimal)price)), ScreenKeys.PeBand).ShouldBe(expected);

    [Theory]
    [InlineData(1, ScreenOutcome.Met)]
    [InlineData(0, ScreenOutcome.NotMet)]
    [InlineData(-5, ScreenOutcome.NotMet)]
    public void TheFreeCashFlowCriterion_NeedsAPositiveLatestYear(int fcf, ScreenOutcome expected) =>
        Outcome(Screen(With(y => y.SetFigure(FundamentalFigures.FreeCashFlow, fcf))), ScreenKeys.FcfPositive).ShouldBe(expected);

    [Fact]
    public void ABankOrAnInsurer_HasFourCriteriaThatDoNotApply_AndTheOthersStillCount()
    {
        var screen = Screen(Input(m =>
        {
            m.Sector = "financials";
            m.Industry = "banks";
        }));

        screen.NotApplicable.ShouldBe(4);
        new[] { ScreenKeys.Roic, ScreenKeys.NetMargin, ScreenKeys.NetDebtEbitda, ScreenKeys.FcfPositive }.ShouldAllBe(k => Outcome(screen, k) == ScreenOutcome.NotApplicable);
        new[] { ScreenKeys.MarketCap, ScreenKeys.RevenueCagr, ScreenKeys.EpsCagr, ScreenKeys.Roe, ScreenKeys.PeBand }.ShouldAllBe(k => Outcome(screen, k) == ScreenOutcome.Met);
    }

    [Fact]
    public void TheScreenAddsNoCheckAndChangesNoCheckLevel()
    {
        // The screen reads the checks; it never writes into them, so a criterion not met cannot become an alert.
        var input = With(y => y.SetFigure(FundamentalFigures.Revenue, 1300m));
        var before = CheckEngine.Evaluate(input, Parameters, NoRates, AsOf).Select(r => (r.Key, r.Level)).ToList();

        Screen(input);

        CheckEngine.Evaluate(input, Parameters, NoRates, AsOf).Select(r => (r.Key, r.Level)).ShouldBe(before);
        CheckKeys.All.ShouldNotContain(ScreenKeys.MarketCap);
        CheckKeys.All.ShouldNotContain(ScreenKeys.FcfPositive);
    }

    [Fact]
    public void TheSameInputGivesTheSameScreen_WhateverOrderTheYearsComeIn()
    {
        var forward = ScreenDetail.Write(Screen(Input()));
        var reversed = ScreenDetail.Write(Screen(Input(m => m.Years = [.. m.Years.AsEnumerable().Reverse()])));

        reversed.ShouldBe(forward);
    }

    [Fact]
    public void TheStoredDetail_ReadsBackToTheSameCriteria_AndIsComparedAsValues()
    {
        var screen = Screen(With(y => y.SetFigure(FundamentalFigures.Revenue, 1300m)));
        var detail = ScreenDetail.Write(screen);

        ScreenDetail.Read(detail).Select(l => (l.Key, l.Outcome, l.Reason)).ShouldBe(screen.Lines.Select(l => (l.Key, l.Outcome, l.Reason)));
        ScreenDetail.Same(detail, screen).ShouldBeTrue();
        // jsonb reorders keys and spacing: the same values in another layout are still the same.
        ScreenDetail.Same(detail.Replace(",", " , "), screen).ShouldBeTrue();
        ScreenDetail.Same(detail, Screen(Input())).ShouldBeFalse();
        ScreenDetail.Same(null, screen).ShouldBeFalse();
    }

    [Fact]
    public void TheNewThresholds_ChangeTheParametersHash() =>
        new CheckParameters().Hash().ShouldNotBe(new CheckParameters { ScreenRoic = 0.12m }.Hash());
}
