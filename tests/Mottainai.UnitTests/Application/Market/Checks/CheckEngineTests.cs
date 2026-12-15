using Mottainai.UnitTests.Application.Market.Funnel;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using static Mottainai.UnitTests.Application.Market.Checks.CheckData;

namespace Mottainai.UnitTests.Application.Market.Checks;

public class CheckEngineTests
{
    [Fact]
    public void AHealthyRankedStock_HasNoAlertsAndNoWarnings()
    {
        var results = CheckEngine.Evaluate(Input(), Parameters, NoRates, AsOf);

        results.Where(r => r.Level is CheckLevel.Alert or CheckLevel.Warn).ShouldBeEmpty();
        results.Select(r => r.Key).ShouldBe(CheckKeys.All.Where(k => k != CheckKeys.Origin));
        Level(Input(), CheckKeys.MaxDrawdown).ShouldBe(CheckLevel.Info);
    }

    [Fact]
    public void AStockWithNothingStored_NeverShowsAGreenLine()
    {
        var empty = Input(m =>
        {
            m.Years = [];
            m.Price = null;
            m.PriceAt = null;
            m.Funnel = null;
            m.Closes = [];
            m.Risk = null;
            m.Moves = null;
            m.RegionVolatility = null;
        });

        var results = CheckEngine.Evaluate(empty, Parameters, NoRates, AsOf);

        results.ShouldNotContain(r => r.Level == CheckLevel.Ok);
        results.Where(r => r.Key != CheckKeys.PriceAge && r.Key != CheckKeys.Origin).ShouldAllBe(r => r.Level == CheckLevel.NoData || r.Level == CheckLevel.NotApplicable);
        // No price at all is an alert of the data question, as the design says.
        Level(empty, CheckKeys.PriceAge).ShouldBe(CheckLevel.Alert);
    }

    // ---------------------------------------------------------------- is it expensive?

    [Theory]
    [InlineData(10, CheckLevel.Ok)]
    [InlineData(12, CheckLevel.Ok)]
    [InlineData(12.01, CheckLevel.Warn)]
    [InlineData(15, CheckLevel.Warn)]
    [InlineData(15.01, CheckLevel.Alert)]
    public void ThePriceIsPlacedAgainstTheBaseAndTheOptimisticValue(double price, CheckLevel expected) =>
        Level(Input(m => m.Price = (decimal)price), CheckKeys.PriceVsRange).ShouldBe(expected);

    [Fact]
    public void TheRunsRangeIsPricedAtTodaysPrice_ConvertedToTheCurrencyOfTheAccounts()
    {
        var input = Input(m =>
        {
            m.Price = 24m;
            m.PriceCurrency = "USD";
        });

        // 24 USD at 2 USD a euro is 12 EUR: exactly the base value.
        var result = Check(input, CheckKeys.PriceVsRange, fx: FunnelData.Rates("USD", 2m));

        result.Level.ShouldBe(CheckLevel.Ok);
        result.Figures["price"].ShouldBe(12m);
        // With no rate for the price's currency there is no honest comparison.
        Check(input, CheckKeys.PriceVsRange).Reason.ShouldBe("no-price");
    }

    [Fact]
    public void ARegionTheFunnelDoesNotRank_SaysSoInsteadOfGuessing()
    {
        var input = Input(m =>
        {
            m.RegionRanked = false;
            m.Region = HomeRegion.Japan;
            m.Funnel = null;
        });

        foreach (var key in new[] { CheckKeys.PriceVsRange, CheckKeys.ImpliedReturn, CheckKeys.QualityVsSector })
        {
            var result = Check(input, key);
            result.Level.ShouldBe(CheckLevel.NoData);
            result.Reason.ShouldBe("no-funnel-region");
        }
    }

    [Fact]
    public void AStockTheRunDroppedBeforeValuingIt_SaysWhichRule()
    {
        var input = Input(m => m.Funnel = Ranked(null, null, 1) with { FailedRule = "excluded-financial", Valuation = null });

        Check(input, CheckKeys.PriceVsRange).Reason.ShouldBe("not-in-funnel:excluded-financial");
        Check(input, CheckKeys.QualityVsSector).Reason.ShouldBe("not-in-funnel:excluded-financial");
    }

    [Fact]
    public void ARangeThatCouldNotBeBuilt_GivesItsReason()
    {
        var input = Input(m => m.Funnel = Ranked(ValuationRange.None("negative-eps", "EUR")));

        Check(input, CheckKeys.PriceVsRange).Reason.ShouldBe("no-valuation:negative-eps");
        Check(input, CheckKeys.ImpliedReturn).Reason.ShouldBe("no-valuation:negative-eps");
    }

    [Fact]
    public void TheImpliedReturnAboveNinePercent_IsFine()
    {
        var result = Check(Input(), CheckKeys.ImpliedReturn);

        result.Level.ShouldBe(CheckLevel.Ok);
        // 1.8 x 15 = 27 over a price of 10, five years: 22 % a year, plus the 2 % dividend yield.
        result.Figures["value"].ShouldBeInRange(0.2m, 0.3m);
    }

    [Theory]
    [InlineData(0.03, CheckLevel.Warn)]
    [InlineData(0.05, CheckLevel.Warn)]
    [InlineData(0.07, CheckLevel.Alert)]
    public void BelowNinePercent_ItIsComparedWithTheRiskFreeReference(double reference, CheckLevel expected)
    {
        // At a price of 22 the 27 of the base scenario is 4.2 % a year, plus the 2 % dividend yield: about 6.2 %.
        var input = Input(m =>
        {
            m.Price = 22m;
            m.Funnel = Ranked(Range(30m, 40m));
            m.Reference = new CheckReference(Guid.CreateVersion7(), (decimal)reference, "T-bills 12m", new DateOnly(2026, 12, 1));
        });

        var result = Check(input, CheckKeys.ImpliedReturn);

        result.Level.ShouldBe(expected);
        result.Figures["reference"].ShouldBe((decimal)reference);
    }

    [Fact]
    public void WithoutAReference_ItComparesOnlyWithNinePercent_AndSaysTheReferenceIsNotSet()
    {
        var result = Check(Input(m =>
        {
            m.Price = 22m;
            m.Funnel = Ranked(Range(30m, 40m));
        }), CheckKeys.ImpliedReturn);

        result.Level.ShouldBe(CheckLevel.Warn);
        result.Notes.ShouldContain("reference-not-set");
        result.Figures.ShouldNotContainKey("reference");
    }

    [Theory]
    [InlineData(7.69, CheckLevel.Ok)]
    [InlineData(13, CheckLevel.Warn)]
    [InlineData(16, CheckLevel.Alert)]
    public void ThePriceToEarningsIsComparedWithItsOwnAverage(double price, CheckLevel expected)
    {
        // Closes of 10 at every year-end over earnings of 0.85 to 1.3 average a P/E of about 9.4; the current one is the price over 1.3.
        var input = Input(m => m.Price = (decimal)price);

        Level(input, CheckKeys.PeVsHistory).ShouldBe(expected);
    }

    [Fact]
    public void TheAverageUsesTheYearsThereAre_ButNeedsThree()
    {
        var two = Input(m => m.Closes = [.. m.Closes.Take(2)]);
        var three = Input(m => m.Closes = [.. m.Closes.Take(3)]);

        Check(two, CheckKeys.PeVsHistory).Reason.ShouldBe("few-pe-points");
        Check(three, CheckKeys.PeVsHistory).Figures["points"].ShouldBe(3);
        Check(Input(m => m.Closes = []), CheckKeys.PeVsHistory).Reason.ShouldBe("no-history");
    }

    // ---------------------------------------------------------------- is it a good business?

    [Theory]
    [InlineData(5, 5, CheckLevel.Ok)]
    [InlineData(5, 4, CheckLevel.Ok)]
    [InlineData(5, 3, CheckLevel.Warn)]
    [InlineData(5, 2, CheckLevel.Alert)]
    [InlineData(4, 4, CheckLevel.Ok)]
    [InlineData(4, 3, CheckLevel.Ok)]
    [InlineData(4, 2, CheckLevel.Alert)]
    [InlineData(3, 2, CheckLevel.Ok)]
    [InlineData(3, 1, CheckLevel.Alert)]
    public void YearsOfFreeCashFlow_ScaleByProportion(int years, int positive, CheckLevel expected)
    {
        var accounts = Years(years);
        for (var i = 0; i < years - positive; i++)
        {
            accounts[i].SetFigure(FundamentalFigures.FreeCashFlow, -5m);
        }

        Level(Input(m => m.Years = accounts), CheckKeys.FcfYears).ShouldBe(expected);
    }

    [Fact]
    public void FewerThanThreeKnownYearsOfCashFlow_IsNoData()
    {
        var accounts = Years(5, y => y.SetFigure(FundamentalFigures.FreeCashFlow, null));
        accounts[3].SetFigure(FundamentalFigures.FreeCashFlow, 10m);
        accounts[4].SetFigure(FundamentalFigures.FreeCashFlow, 10m);

        Check(Input(m => m.Years = accounts), CheckKeys.FcfYears).Reason.ShouldBe("few-years");
    }

    [Fact]
    public void TheMarginTrend_CountsTheFallsInARow_AndIgnoresChangesWithinTheTolerance()
    {
        // Margins 10 %, 10 %, 9 %, 8 %: two falls in a row.
        var falling = Years(4, Flat);
        falling[2].SetFigure(FundamentalFigures.OperatingIncome, 90m);
        falling[3].SetFigure(FundamentalFigures.OperatingIncome, 80m);
        Check(Input(m => m.Years = falling), CheckKeys.MarginTrend).Level.ShouldBe(CheckLevel.Warn);

        // Four falls: 10, 9, 8, 7, 6 %.
        var worse = Years(5, Flat);
        for (var i = 0; i < 5; i++)
        {
            worse[i].SetFigure(FundamentalFigures.OperatingIncome, 100m - i * 10m);
        }

        var alert = Check(Input(m => m.Years = worse), CheckKeys.MarginTrend);
        alert.Level.ShouldBe(CheckLevel.Alert);
        alert.Figures["falls"].ShouldBe(4);

        // A drop of a tenth of a point is stable.
        var steady = Years(4, Flat);
        steady[3].SetFigure(FundamentalFigures.OperatingIncome, 99m);
        Level(Input(m => m.Years = steady), CheckKeys.MarginTrend).ShouldBe(CheckLevel.Ok);

        // Rising after a fall is fine.
        var recovering = Years(4, Flat);
        recovering[1].SetFigure(FundamentalFigures.OperatingIncome, 80m);
        Level(Input(m => m.Years = recovering), CheckKeys.MarginTrend).ShouldBe(CheckLevel.Ok);
    }

    [Fact]
    public void TheMarginTrendNeedsRevenue_AndSaysItDoesNot()
    {
        var noRevenue = FunnelData.Years(5);

        Check(Input(m => m.Years = noRevenue), CheckKeys.MarginTrend).Reason.ShouldBe("no-revenue");
    }

    [Theory]
    [InlineData(100, CheckLevel.Ok)]
    [InlineData(50, CheckLevel.Ok)]
    [InlineData(49.9, CheckLevel.Info)]
    [InlineData(33, CheckLevel.Info)]
    [InlineData(32.9, CheckLevel.Warn)]
    [InlineData(10, CheckLevel.Warn)]
    [InlineData(9.9, CheckLevel.Alert)]
    [InlineData(0, CheckLevel.Alert)]
    public void TheQualityPercentile_HasItsBands(double percentile, CheckLevel expected) =>
        Level(Input(m => m.Funnel = Ranked(quality: (decimal)percentile)), CheckKeys.QualityVsSector).ShouldBe(expected);

    [Fact]
    public void WithoutAQualityPercentile_ItIsNoData()
    {
        Check(Input(m => m.Funnel = Ranked(quality: null)), CheckKeys.QualityVsSector).Reason.ShouldBe("no-quality");
        Check(Input(m => m.Funnel = null), CheckKeys.QualityVsSector).Reason.ShouldBe("not-evaluated");
    }

    // ---------------------------------------------------------------- can it handle its debt?

    [Theory]
    [InlineData(100, CheckLevel.Ok)] // 100 / 150: 0.67
    [InlineData(299.9, CheckLevel.Ok)] // just under 2
    [InlineData(300, CheckLevel.Warn)] // exactly 2
    [InlineData(450, CheckLevel.Warn)] // exactly 3
    [InlineData(450.3, CheckLevel.Alert)]
    public void NetDebtOverEbitda_HasItsBands(double netDebt, CheckLevel expected)
    {
        var accounts = Years(5, y =>
        {
            y.SetFigure(FundamentalFigures.TotalDebt, (decimal)netDebt + 50m);
            y.SetFigure(FundamentalFigures.Cash, 50m);
        });

        Level(Input(m => m.Years = accounts), CheckKeys.NetDebtEbitda).ShouldBe(expected);
    }

    [Fact]
    public void NetCash_IsFine_AndDebtWithAnEbitdaThatIsNotPositive_IsAnAlert()
    {
        var cash = Years(5, y =>
        {
            y.SetFigure(FundamentalFigures.TotalDebt, 10m);
            y.SetFigure(FundamentalFigures.Cash, 80m);
            y.SetFigure(FundamentalFigures.Ebitda, -5m);
        });
        var debtNoEbitda = Years(5, y => y.SetFigure(FundamentalFigures.Ebitda, -5m));

        var net = Check(Input(m => m.Years = cash), CheckKeys.NetDebtEbitda);
        net.Level.ShouldBe(CheckLevel.Ok);
        net.Reason.ShouldBe("net-cash");
        var alert = Check(Input(m => m.Years = debtNoEbitda), CheckKeys.NetDebtEbitda);
        alert.Level.ShouldBe(CheckLevel.Alert);
        alert.Reason.ShouldBe("ebitda-not-positive");
    }

    [Fact]
    public void MissingDebtFigures_AreNoData()
    {
        var accounts = Years(5, y =>
        {
            y.SetFigure(FundamentalFigures.TotalDebt, null);
            y.SetFigure(FundamentalFigures.NetDebt, null);
        });
        var noEbitda = Years(5, y =>
        {
            y.SetFigure(FundamentalFigures.Ebitda, null);
            y.SetFigure(FundamentalFigures.TotalDebt, 300m);
        });

        Check(Input(m => m.Years = accounts), CheckKeys.NetDebtEbitda).Reason.ShouldBe("no-net-debt");
        Check(Input(m => m.Years = noEbitda), CheckKeys.NetDebtEbitda).Reason.ShouldBe("no-ebitda");
    }

    [Fact]
    public void ABankOrAnInsurer_HasNoDebtCashFlowPayoutOrMarginLines_ButTheRestStillRun()
    {
        var bank = Input(m =>
        {
            m.Sector = "financials";
            m.Industry = "banks";
        });

        var results = CheckEngine.Evaluate(bank, Parameters, NoRates, AsOf);

        foreach (var key in new[] { CheckKeys.NetDebtEbitda, CheckKeys.FcfYears, CheckKeys.Payout, CheckKeys.MarginTrend, CheckKeys.Roic, CheckKeys.RoicYears, CheckKeys.NetMargin, CheckKeys.InterestCoverage })
        {
            results.Single(r => r.Key == key).Level.ShouldBe(CheckLevel.NotApplicable);
        }

        results.Single(r => r.Key == CheckKeys.Dilution).Level.ShouldBe(CheckLevel.Ok);
        results.Single(r => r.Key == CheckKeys.PriceAge).Level.ShouldBe(CheckLevel.Ok);
        CheckEngine.IsFinancial("financials", null).ShouldBeTrue();
        CheckEngine.IsFinancial("industrials", null).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0.0, CheckLevel.Ok)]
    [InlineData(0.0099, CheckLevel.Ok)]
    [InlineData(0.01, CheckLevel.Warn)]
    [InlineData(0.02, CheckLevel.Warn)]
    [InlineData(0.0201, CheckLevel.Alert)]
    public void ShareGrowth_HasItsBands(double yearly, CheckLevel expected)
    {
        var accounts = Years(5);
        var latest = accounts[^1];
        var earlier = accounts.Single(y => y.FiscalYear == latest.FiscalYear - 3);
        earlier.SetFigure(FundamentalFigures.SharesOutstanding, 100m);
        latest.SetFigure(FundamentalFigures.SharesOutstanding, Math.Round(100m * (decimal)Math.Pow(1 + yearly, 3), 2));

        Level(Input(m => m.Years = accounts), CheckKeys.Dilution).ShouldBe(expected);
    }

    [Fact]
    public void WithoutAShareCountOnTheSameBasis_DilutionIsNoData()
    {
        var accounts = Years(5, y => y.SetFigure(FundamentalFigures.SharesOutstanding, null));

        Check(Input(m => m.Years = accounts), CheckKeys.Dilution).Reason.ShouldBe("no-shares");
    }

    [Theory]
    [InlineData(-20, CheckLevel.Ok)] // 25 %
    [InlineData(-55, CheckLevel.Ok)] // 69 %
    [InlineData(-56, CheckLevel.Warn)] // 70 %
    [InlineData(-80, CheckLevel.Warn)] // 100 %
    [InlineData(-81, CheckLevel.Alert)]
    public void ThePayout_IsTheDividendOverTheFreeCashFlow(double dividends, CheckLevel expected)
    {
        var accounts = Years(5, y => y.SetFigure(FundamentalFigures.DividendsPaid, (decimal)dividends));

        Level(Input(m => m.Years = accounts), CheckKeys.Payout).ShouldBe(expected);
    }

    [Fact]
    public void NoDividend_IsInformation_AndADividendOverNegativeCashFlow_IsAnAlert()
    {
        var none = Years(5, y => y.SetFigure(FundamentalFigures.DividendsPaid, 0m));
        var unknown = Years(5, y => y.SetFigure(FundamentalFigures.DividendsPaid, null));
        var burning = Years(5, y => y.SetFigure(FundamentalFigures.FreeCashFlow, -10m));

        Check(Input(m => m.Years = none), CheckKeys.Payout).Level.ShouldBe(CheckLevel.Info);
        Check(Input(m => m.Years = unknown), CheckKeys.Payout).Level.ShouldBe(CheckLevel.NoData);
        Check(Input(m => m.Years = burning), CheckKeys.Payout).Level.ShouldBe(CheckLevel.Alert);
    }

    // ---------------------------------------------------------------- is it risky?

    [Fact]
    public void TheMaximumFall_IsAlwaysInformation()
    {
        var result = Check(Input(m => m.Risk = new CheckRisk(new DateOnly(2026, 12, 15), 9.5m, 0.2m, -0.8m)), CheckKeys.MaxDrawdown);

        result.Level.ShouldBe(CheckLevel.Info);
        result.Figures["drawdown"].ShouldBe(-0.8m);
        Check(Input(m => m.Risk = null), CheckKeys.MaxDrawdown).Level.ShouldBe(CheckLevel.NoData);
    }

    [Theory]
    [InlineData(0.25, CheckLevel.Ok)]
    [InlineData(0.2, CheckLevel.Ok)]
    [InlineData(0.26, CheckLevel.Warn)]
    [InlineData(0.375, CheckLevel.Warn)]
    [InlineData(0.38, CheckLevel.Alert)]
    public void VolatilityIsComparedWithTheMedianOfItsRegion(double volatility, CheckLevel expected) =>
        Level(Input(m => m.Risk = new CheckRisk(new DateOnly(2026, 12, 15), 10m, (decimal)volatility, -0.2m)), CheckKeys.Volatility).ShouldBe(expected);

    [Fact]
    public void ARegionWithTooFewStocksWithHistory_GivesNoMedian()
    {
        Check(Input(m => m.RegionVolatility = new RegionVolatility(0.25m, 29)), CheckKeys.Volatility).Reason.ShouldBe("few-region-peers");
        Check(Input(m => m.RegionVolatility = new RegionVolatility(0.25m, 30)), CheckKeys.Volatility).Level.ShouldBe(CheckLevel.Ok);
        Check(Input(m => m.RegionVolatility = null), CheckKeys.Volatility).Reason.ShouldBe("few-region-peers");
    }

    [Theory]
    [InlineData(129.9, CheckLevel.Ok)]
    [InlineData(130, CheckLevel.Warn)]
    [InlineData(160, CheckLevel.Warn)]
    [InlineData(160.1, CheckLevel.Alert)]
    public void TheRiseInTwelveMonths_HasItsBands(double last, CheckLevel expected) =>
        Level(Input(m => m.Moves = new CheckMoves(new DateOnly(2026, 12, 15), (decimal)last, new DateOnly(2025, 12, 15), 100m)), CheckKeys.Rise12M).ShouldBe(expected);

    [Theory]
    [InlineData(80.1, CheckLevel.Ok)]
    [InlineData(80, CheckLevel.Warn)]
    [InlineData(60, CheckLevel.Warn)]
    [InlineData(59.9, CheckLevel.Alert)]
    [InlineData(150, CheckLevel.Ok)]
    public void TheFallInTwelveMonths_HasItsBands(double last, CheckLevel expected) =>
        Level(Input(m => m.Moves = new CheckMoves(new DateOnly(2026, 12, 15), (decimal)last, new DateOnly(2025, 12, 15), 100m)), CheckKeys.Fall12M).ShouldBe(expected);

    [Fact]
    public void WithoutAYearOfBars_TheMovesAreNoData() =>
        Check(Input(m => m.Moves = null), CheckKeys.Rise12M).Reason.ShouldBe("no-history");

    // ---------------------------------------------------------------- is the data reliable?

    [Theory]
    [InlineData(2026, 8, 20, CheckLevel.Ok)] // under 4 months
    [InlineData(2025, 12, 20, CheckLevel.Ok)] // 11.8 months
    [InlineData(2025, 12, 14, CheckLevel.Warn)] // 12 months
    [InlineData(2025, 6, 15, CheckLevel.Warn)] // 18 months
    [InlineData(2025, 6, 1, CheckLevel.Alert)] // 18.5 months
    public void TheAgeOfAnOfficialReport_IsCountedFromItsFilingDate(int year, int month, int day, CheckLevel expected)
    {
        var accounts = Years(5, y => y.Source = "sec");
        accounts[^1].FiledOn = new DateOnly(year, month, day);

        var result = Check(Input(m => m.Years = accounts), CheckKeys.ReportAge);

        result.Labels["basis"].ShouldBe("filed");
        result.Notes.ShouldNotContain("approximate");
        result.Level.ShouldBe(expected);
    }

    [Fact]
    public void TheAgeOfAYahooReport_IsCountedFromThePeriodEnd_AndSaysItIsApproximate()
    {
        var result = Check(Input(m => m.Years = Years(5, y => y.Source = "yahoo-fundamentals")), CheckKeys.ReportAge);

        result.Labels["basis"].ShouldBe("period-end");
        result.Notes.ShouldContain("approximate");
        // Fiscal year 2025 ended 2025-12-31: about 11.5 months before the as-of.
        result.Level.ShouldBe(CheckLevel.Ok);
    }

    [Theory]
    [InlineData(1, CheckLevel.Ok)] // an hour ago
    [InlineData(24, CheckLevel.Ok)] // yesterday, a Monday
    [InlineData(48, CheckLevel.Warn)] // Sunday: not the latest session nor the one before
    [InlineData(168, CheckLevel.Warn)] // 7 days
    [InlineData(200, CheckLevel.Alert)] // 8 days
    public void TheAgeOfThePrice_HasItsBands(int hoursBefore, CheckLevel expected) =>
        Level(Input(m => m.PriceAt = AsOf.AddHours(-hoursBefore)), CheckKeys.PriceAge).ShouldBe(expected);

    [Fact]
    public void OnAMondayMorning_FridaysPriceIsStillTheOneBefore()
    {
        var monday = new DateTimeOffset(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);
        var input = Input(m => m.PriceAt = new DateTimeOffset(2026, 12, 11, 20, 0, 0, TimeSpan.Zero));

        CheckEngine.Evaluate(input, Parameters, NoRates, monday).Single(r => r.Key == CheckKeys.PriceAge).Level.ShouldBe(CheckLevel.Ok);
    }

    [Fact]
    public void TheOriginLine_ListsWhatTheOtherLinesRestOn_AndIsAbsentWhenThereIsNothingToSay()
    {
        CheckEngine.Evaluate(Input(), Parameters, NoRates, AsOf).ShouldNotContain(r => r.Key == CheckKeys.Origin);

        var flags = new Dictionary<string, IReadOnlyList<string>> { ["ebitda"] = ["derived"], ["dividendsPaid"] = ["inferred", "other"] };
        var input = Input(m =>
        {
            m.Origin = ClassificationOrigin.Yahoo;
            m.Years = Years(5, y => y.Source = "yahoo-fundamentals");
            m.Flags = flags;
            m.Closes = [];
        });

        var origin = Check(input, CheckKeys.Origin);

        origin.Level.ShouldBe(CheckLevel.Info);
        origin.Notes.ShouldBe(["figure:dividendsPaid:inferred", "figure:ebitda:derived", "not-enough-data:pe-vs-history", "personal-use-source", "sector:draft-map"]);
    }

    // ---------------------------------------------------------------- the whole

    [Fact]
    public void TheSameInput_InAnyOrderOfTheYears_GivesTheSameResults()
    {
        var forward = Input();
        var reversed = Input(m => m.Years = [.. m.Years.AsEnumerable().Reverse()]);
        var shuffled = Input(m => m.Years = [.. m.Years.OrderBy(y => y.FiscalYear % 3).ThenBy(y => y.FiscalYear)]);

        var expected = Describe(CheckEngine.Evaluate(forward, Parameters, NoRates, AsOf));

        Describe(CheckEngine.Evaluate(reversed, Parameters, NoRates, AsOf)).ShouldBe(expected);
        Describe(CheckEngine.Evaluate(shuffled, Parameters, NoRates, AsOf)).ShouldBe(expected);
        Describe(CheckEngine.Evaluate(forward, Parameters, NoRates, AsOf)).ShouldBe(expected);
    }

    [Fact]
    public void TheSummary_CountsEachLevelOnce_AndLeavesOutWhatDoesNotApply()
    {
        var bank = Input(m =>
        {
            m.Sector = "financials";
            m.Industry = "banks";
            m.Price = 20m;
        });

        var summary = CheckSummary.Of(CheckEngine.Evaluate(bank, Parameters, NoRates, AsOf));

        summary.Total.Total.ShouldBe(CheckKeys.All.Count - 1 - 8); // no origin row, eight lines do not apply
        summary.Total.Alerts.ShouldBe(2); // the price above the optimistic value, and a price-to-earnings far above its own average
        summary.PerQuestion[CheckQuestion.Debt].Total.ShouldBe(1); // only the dilution line
        CheckSummary.Severity(CheckLevel.Alert).ShouldBeLessThan(CheckSummary.Severity(CheckLevel.Warn));
        CheckSummary.Severity(CheckLevel.Warn).ShouldBeLessThan(CheckSummary.Severity(CheckLevel.Ok));
    }

    private static string Describe(IReadOnlyList<CheckResult> results) =>
        string.Join('|', results.Select(r => $"{r.Key}:{r.Level}:{r.Reason}:{string.Join(',', r.Figures.Select(f => $"{f.Key}={f.Value}"))}:{string.Join(',', r.Labels.Select(f => $"{f.Key}={f.Value}"))}:{string.Join(',', r.Notes)}"));
}
