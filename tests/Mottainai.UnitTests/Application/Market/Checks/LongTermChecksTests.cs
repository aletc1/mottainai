using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using static Mottainai.UnitTests.Application.Market.Checks.CheckData;

namespace Mottainai.UnitTests.Application.Market.Checks;

/// <summary>The checks of the long-term method (INV-7b): growth, the returns the business earns, the price bands and the interest cover.</summary>
public class LongTermChecksTests
{
    private static CheckInput With(List<MarketFundamentalYear> years, Action<Mutable>? tweak = null) =>
        Input(m =>
        {
            m.Years = years;
            tweak?.Invoke(m);
        });

    // ---------------------------------------------------------------- is it growing?

    [Fact]
    public void TheHealthyGrowingCompany_IsFineOnEveryGrowthLine()
    {
        foreach (var key in new[] { CheckKeys.RevenueCagr, CheckKeys.EpsCagr, CheckKeys.FcfPerShareCagr, CheckKeys.SalesVsProfit })
        {
            Level(Input(), key).ShouldBe(CheckLevel.Ok, key);
            CheckKeys.QuestionOf(key).ShouldBe(CheckQuestion.Growth);
        }

        var revenue = Check(Input(), CheckKeys.RevenueCagr);
        // 1,000 to 1,400 over four years.
        revenue.Figures["rate"].ShouldBeInRange(0.087m, 0.089m);
        revenue.Figures["years"].ShouldBe(4);
        revenue.Labels["firstYear"].ShouldBe("2021");
        revenue.Labels["lastYear"].ShouldBe("2025");
    }

    [Theory]
    [InlineData(1400, CheckLevel.Ok)] // 8.8 %
    [InlineData(1300, CheckLevel.Warn)] // 6.8 %
    [InlineData(1000, CheckLevel.Warn)] // 0 %
    [InlineData(900, CheckLevel.Alert)] // a fall
    public void TheRevenueGrowth_HasItsBands(int latestRevenue, CheckLevel expected)
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.Revenue, latestRevenue);

        Level(With(years), CheckKeys.RevenueCagr).ShouldBe(expected);
    }

    [Fact]
    public void TheGrowthNeedsThreeYearsBetweenItsFirstAndLastPoint_AndAPositiveStart()
    {
        // Four accounts span three years: enough. Three span two: not enough.
        Check(With(Years(4)), CheckKeys.EpsCagr).Level.ShouldNotBe(CheckLevel.NoData);
        Check(With(Years(3)), CheckKeys.EpsCagr).Reason.ShouldBe("few-years");

        var lossStart = Years(5);
        lossStart[0].SetFigure(FundamentalFigures.EpsDiluted, -0.2m);
        Check(With(lossStart), CheckKeys.EpsCagr).Reason.ShouldBe("non-positive-base");

        var lossEnd = Years(5);
        lossEnd[^1].SetFigure(FundamentalFigures.EpsDiluted, -0.1m);
        var result = Check(With(lossEnd), CheckKeys.EpsCagr);
        result.Level.ShouldBe(CheckLevel.Alert);
        result.Reason.ShouldBe("latest-not-positive");
        result.Figures.ShouldNotContainKey("rate");
    }

    [Fact]
    public void ARevenueSeriesWithNoRevenue_SaysSo_AndNeverGuessesAGrowth()
    {
        var years = Years(5, y => y.SetFigure(FundamentalFigures.Revenue, null));

        Check(With(years), CheckKeys.RevenueCagr).Reason.ShouldBe("no-revenue");
        Check(With(years), CheckKeys.SalesVsProfit).Reason.ShouldBe("no-revenue");
        Check(With(years), CheckKeys.NetMargin).Reason.ShouldBe("no-revenue");
    }

    [Theory]
    [InlineData(100, CheckLevel.Warn)] // net profit fell from 140 to 100 while sales grew
    [InlineData(300, CheckLevel.Ok)]
    public void SalesThatGrowWhileProfitFalls_IsAWarning(int latestNetIncome, CheckLevel expected)
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.NetIncome, latestNetIncome);

        Level(With(years), CheckKeys.SalesVsProfit).ShouldBe(expected);
    }

    [Fact]
    public void AProfitThatTurnedIntoALoss_CountsAsAFall_WhileSalesGrow()
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.NetIncome, -20m);

        var result = Check(With(years), CheckKeys.SalesVsProfit);

        result.Level.ShouldBe(CheckLevel.Warn);
        result.Reason.ShouldBe("profit-not-positive");
    }

    [Theory]
    [InlineData(80, CheckLevel.Ok)] // free cash flow per share rises from 0.4 to 0.8
    [InlineData(40, CheckLevel.Warn)] // flat
    public void FreeCashFlowPerShare_MustRise(int latestFcf, CheckLevel expected)
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.FreeCashFlow, latestFcf);

        Level(With(years), CheckKeys.FcfPerShareCagr).ShouldBe(expected);
    }

    [Fact]
    public void TheCagrIsTheSameWhateverOrderTheYearsComeIn()
    {
        var forward = Describe(CheckEngine.Evaluate(Input(), Parameters, NoRates, AsOf).Where(r => CheckKeys.QuestionOf(r.Key) == CheckQuestion.Growth));
        var reversed = Describe(CheckEngine.Evaluate(Input(m => m.Years = [.. m.Years.AsEnumerable().Reverse()]), Parameters, NoRates, AsOf).Where(r => CheckKeys.QuestionOf(r.Key) == CheckQuestion.Growth));

        reversed.ShouldBe(forward);
    }

    // ---------------------------------------------------------------- the returns the business earns

    [Fact]
    public void TheRoic_IsOperatingIncomeAfterTaxOverEquityPlusNetDebt_AndSaysTheTaxIsAnAssumption()
    {
        var result = Check(Input(), CheckKeys.Roic);

        // Operating income 140 less 25 % tax is 105, over equity 500 plus net debt 50.
        result.Level.ShouldBe(CheckLevel.Ok);
        result.Figures["value"].ShouldBeInRange(0.190m, 0.192m);
        result.Labels["taxBasis"].ShouldBe("notional");
        result.Notes.ShouldContain("notional-tax");
    }

    [Fact]
    public void WithTheirOwnPretaxIncomeAndTax_TheEffectiveRateIsUsed()
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.PretaxIncome, 200m);
        years[^1].SetFigure(FundamentalFigures.IncomeTaxExpense, 20m);

        var result = Check(With(years), CheckKeys.Roic);

        result.Labels["taxBasis"].ShouldBe("effective");
        result.Figures["taxRate"].ShouldBe(0.1m);
        // 140 less 10 % is 126, over 550.
        result.Figures["value"].ShouldBeInRange(0.229m, 0.230m);
        result.Notes.ShouldContain("very-high");
        result.Notes.ShouldNotContain("notional-tax");
    }

    [Fact]
    public void ATaxBenefitOrALossBeforeTax_FallsBackToTheNotionalRate_AndAnImpossibleRateIsCapped()
    {
        var benefit = Years(5);
        benefit[^1].SetFigure(FundamentalFigures.PretaxIncome, 200m);
        benefit[^1].SetFigure(FundamentalFigures.IncomeTaxExpense, -30m);
        Check(With(benefit), CheckKeys.Roic).Labels["taxBasis"].ShouldBe("notional");

        var loss = Years(5);
        loss[^1].SetFigure(FundamentalFigures.PretaxIncome, -50m);
        loss[^1].SetFigure(FundamentalFigures.IncomeTaxExpense, 5m);
        Check(With(loss), CheckKeys.Roic).Labels["taxBasis"].ShouldBe("notional");

        var heavy = Years(5);
        heavy[^1].SetFigure(FundamentalFigures.PretaxIncome, 100m);
        heavy[^1].SetFigure(FundamentalFigures.IncomeTaxExpense, 90m);
        Check(With(heavy), CheckKeys.Roic).Figures["taxRate"].ShouldBe(0.5m);
    }

    [Theory]
    [InlineData(500, CheckLevel.Ok)] // 105 over 550: 19 %
    [InlineData(1000, CheckLevel.Ok)] // 105 over 1,050: exactly 10 %
    [InlineData(1500, CheckLevel.Warn)] // 105 over 1,550: 6.8 %
    [InlineData(3000, CheckLevel.Alert)] // 105 over 3,050: 3.4 %
    public void TheRoic_HasItsBands(int equity, CheckLevel expected) =>
        Level(With(Years(5, y => y.SetFigure(FundamentalFigures.Equity, equity))), CheckKeys.Roic).ShouldBe(expected);

    [Fact]
    public void TheRoic_NeedsEquityNetDebtAndOperatingIncome_AndAPositiveInvestedCapital()
    {
        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.Equity, null))), CheckKeys.Roic).Reason.ShouldBe("no-equity");
        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.OperatingIncome, null))), CheckKeys.Roic).Reason.ShouldBe("no-operating-income");
        Check(With(Years(5, y =>
        {
            y.SetFigure(FundamentalFigures.TotalDebt, null);
            y.SetFigure(FundamentalFigures.Cash, null);
        })), CheckKeys.Roic).Reason.ShouldBe("no-net-debt");
        // A large net cash position can take invested capital to zero or below: there is no meaningful return on it.
        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.Cash, 700m))), CheckKeys.Roic).Reason.ShouldBe("invested-capital-not-positive");
    }

    [Fact]
    public void AYearWithALoss_PaysNoTax_AndGivesANegativeReturn()
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.OperatingIncome, -55m);

        var result = Check(With(years), CheckKeys.Roic);

        result.Level.ShouldBe(CheckLevel.Alert);
        result.Figures["value"].ShouldBe(-0.1m);
    }

    [Theory]
    [InlineData(5, 5, CheckLevel.Ok)]
    [InlineData(5, 4, CheckLevel.Ok)]
    [InlineData(5, 3, CheckLevel.Warn)]
    [InlineData(5, 2, CheckLevel.Alert)]
    public void TheYearsWithAGoodRoic_ScaleByProportion(int years, int good, CheckLevel expected)
    {
        var accounts = Years(years);
        // A poor year: operating income of 10, a return of about 1 %; the capital stays the same, so a year's return depends on its own income only.
        for (var i = 0; i < years - good; i++)
        {
            accounts[i].SetFigure(FundamentalFigures.OperatingIncome, 10m);
        }

        var result = Check(With(accounts), CheckKeys.RoicYears);

        result.Level.ShouldBe(expected);
        result.Figures["known"].ShouldBe(years);
        result.Figures["good"].ShouldBe(good);
    }

    [Fact]
    public void FewerThanThreeKnownYearsOfRoic_IsNoData()
    {
        var accounts = Years(5, y => y.SetFigure(FundamentalFigures.Equity, null));
        accounts[3].SetFigure(FundamentalFigures.Equity, 500m);
        accounts[4].SetFigure(FundamentalFigures.Equity, 500m);

        Check(With(accounts), CheckKeys.RoicYears).Reason.ShouldBe("few-years");
    }

    [Theory]
    [InlineData(196, CheckLevel.Ok)] // 39 % on equity of 500
    [InlineData(50, CheckLevel.Warn)] // 10 %... below the 15 % line and above the 8 % one
    [InlineData(20, CheckLevel.Alert)]
    public void TheRoe_HasItsBands(int netIncome, CheckLevel expected)
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.NetIncome, netIncome);

        Level(With(years), CheckKeys.Roe).ShouldBe(expected);
    }

    [Fact]
    public void ANegativeEquity_IsNoData_NeverAFlatteringRoe()
    {
        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.Equity, -100m))), CheckKeys.Roe).Reason.ShouldBe("negative-equity");
        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.Equity, null))), CheckKeys.Roe).Reason.ShouldBe("no-equity");
    }

    [Fact]
    public void ARoeOverHeavyDebt_SaysItMayBeInflated()
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.TotalDebt, 700m);
        years[^1].SetFigure(FundamentalFigures.Cash, 50m);

        // Net debt 650 over an EBITDA of 150 is above 3.
        Check(With(years), CheckKeys.Roe).Notes.ShouldContain("leverage-inflated");
        Check(Input(), CheckKeys.Roe).Notes.ShouldNotContain("leverage-inflated");
    }

    [Theory]
    [InlineData(196, CheckLevel.Ok)] // 14 %
    [InlineData(100, CheckLevel.Warn)] // 7 %
    [InlineData(-10, CheckLevel.Alert)]
    public void TheNetMargin_HasItsBands(int netIncome, CheckLevel expected)
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.NetIncome, netIncome);

        Level(With(years), CheckKeys.NetMargin).ShouldBe(expected);
    }

    [Theory]
    [InlineData(10, CheckLevel.Ok)] // 14 times
    [InlineData(35, CheckLevel.Warn)] // 4 times
    [InlineData(100, CheckLevel.Alert)] // 1.4 times
    public void TheInterestCover_HasItsBands(int interest, CheckLevel expected)
    {
        var years = Years(5);
        years[^1].SetFigure(FundamentalFigures.InterestExpense, interest);

        Level(With(years), CheckKeys.InterestCoverage).ShouldBe(expected);
    }

    [Fact]
    public void NoInterestIsFine_ButAMissingFigureIsNoData()
    {
        var none = Years(5);
        none[^1].SetFigure(FundamentalFigures.InterestExpense, 0m);
        var fine = Check(With(none), CheckKeys.InterestCoverage);
        fine.Level.ShouldBe(CheckLevel.Ok);
        fine.Reason.ShouldBe("no-interest-cost");

        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.InterestExpense, null))), CheckKeys.InterestCoverage).Reason.ShouldBe("no-interest-expense");
    }

    // ---------------------------------------------------------------- the price

    [Theory]
    [InlineData(10, CheckLevel.Ok)] // 7.7 times earnings of 1.3
    [InlineData(6.5, CheckLevel.Ok)] // exactly 5 times: the edge belongs to the band
    [InlineData(39, CheckLevel.Ok)] // exactly 30 times
    [InlineData(40, CheckLevel.Warn)] // 30.8 times
    [InlineData(65, CheckLevel.Warn)] // exactly 50 times
    [InlineData(66, CheckLevel.Alert)] // 50.8 times
    public void ThePriceToEarningsBand_HasItsBands(double price, CheckLevel expected) =>
        Level(Input(m => m.Price = (decimal)price), CheckKeys.PeBand).ShouldBe(expected);

    [Fact]
    public void ATooLowPriceToEarnings_IsAWarning_NotGoodNews()
    {
        Level(Input(m => m.Price = 3m), CheckKeys.PeBand).ShouldBe(CheckLevel.Warn);
    }

    [Fact]
    public void ThePegAndThePriceOverFreeCashFlow_AreInformationOnly_AndLabelledTrailing()
    {
        var peg = Check(Input(), CheckKeys.Peg);
        peg.Level.ShouldBe(CheckLevel.Info);
        peg.Labels["basis"].ShouldBe("trailing");
        // 7.7 times over 11.2 percent a year.
        peg.Figures["peg"].ShouldBeInRange(0.6m, 0.8m);

        var pfcf = Check(Input(), CheckKeys.PFcf);
        pfcf.Level.ShouldBe(CheckLevel.Info);
        // Free cash flow 80 over 100 shares is 0.8 a share, against a price of 10.
        pfcf.Figures["ratio"].ShouldBe(12.5m);
        pfcf.Figures["yield"].ShouldBe(0.08m);
    }

    [Fact]
    public void ThePegNeedsPositiveGrowth_AndThePriceOverFreeCashFlowPositiveCash()
    {
        var shrinking = Years(5);
        shrinking[^1].SetFigure(FundamentalFigures.EpsDiluted, 0.5m);
        Check(With(shrinking), CheckKeys.Peg).Reason.ShouldBe("growth-not-positive");

        var burning = Years(5);
        burning[^1].SetFigure(FundamentalFigures.FreeCashFlow, -5m);
        Check(With(burning), CheckKeys.PFcf).Reason.ShouldBe("fcf-not-positive");
        Check(With(Years(5, y => y.SetFigure(FundamentalFigures.SharesOutstanding, null))), CheckKeys.PFcf).Reason.ShouldBe("no-shares");
    }

    [Fact]
    public void TheNewParameters_ChangeTheHash()
    {
        new CheckParameters().Hash().ShouldNotBe(new CheckParameters { RoicOk = 0.12m }.Hash());
        new CheckParameters().Hash().ShouldNotBe(new CheckParameters { NotionalTaxRate = 0.21m }.Hash());
        new CheckParameters().Hash().ShouldBe(new CheckParameters().Hash());
    }

    private static string Describe(IEnumerable<CheckResult> results) =>
        string.Join('|', results.Select(r => $"{r.Key}:{r.Level}:{r.Reason}:{string.Join(',', r.Figures.Select(f => $"{f.Key}={f.Value}"))}"));
}
