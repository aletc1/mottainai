using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using static Mottainai.UnitTests.Application.Market.Funnel.FunnelData;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class FunnelStageTests
{
    [Fact]
    public void AHealthyCompany_IsScoredAndRanked()
    {
        var e = RunOne(Company("ok"));

        e.Stage.ShouldBe(5);
        e.Reason.ShouldBeNull();
        e.GlobalRank.ShouldBe(1);
        e.Quality.ShouldBe(0.1m);
        e.NetDebtEbitda.ShouldBe(0.333333m);
        e.Metrics!.FcfRule.ShouldBe("3/4"); // only four years exist: 3 of 4 instead of 4 of 5
    }

    // ---- stage 0

    [Fact]
    public void AMarketCapAtTheThreshold_Passes_AndOneCentBelow_FailsTheSizeRuleNotTheData()
    {
        RunOne(Company("a") with { MarketCapEur = 300_000_000m }).Stage.ShouldBe(5);

        var below = RunOne(Company("b") with { MarketCapEur = 299_999_999.99m });
        (below.Stage, below.Reason, below.FailedRule).ShouldBe((0, FunnelReason.Filter, "min-market-cap"));
    }

    [Theory]
    [InlineData(7 * 24 * 3600, true)]
    [InlineData(7 * 24 * 3600 + 1, false)]
    public void APriceSevenDaysOldPasses_AndOneSecondOlderIsStale(int ageSeconds, bool passes)
    {
        var e = RunOne(Company("p") with { PriceAt = AsOf.AddSeconds(-ageSeconds) });

        (e.Stage == 5).ShouldBe(passes);
        if (!passes)
        {
            (e.Stage, e.Reason, e.FailedRule).ShouldBe((0, FunnelReason.Data, "stale-price"));
        }
    }

    [Fact]
    public void MissingData_IsReportedAsDataAtStageZero_WithWhatIsMissing()
    {
        RunOne(Company("a") with { HasSymbol = false }).FailedRule.ShouldBe("no-symbol");
        RunOne(Company("b") with { MarketCapEur = null }).FailedRule.ShouldBe("no-market-cap");
        RunOne(Company("c") with { Price = null }).FailedRule.ShouldBe("no-price");
        RunOne(Company("d") with { SectorKey = null }).FailedRule.ShouldBe("no-sector");

        var few = RunOne(Company("e", years: Years(3)));
        (few.Stage, few.Reason, few.FailedRule, few.FailedValue).ShouldBe((0, FunnelReason.Data, "few-years", "3"));
    }

    [Fact]
    public void WhatIsNotAnOrdinaryRankedShare_IsFilteredWithTheRule()
    {
        RunOne(Company("a") with { IsActive = false }).FailedRule.ShouldBe("inactive");
        RunOne(Company("b") with { SecurityType = "ADR" }).FailedRule.ShouldBe("security-type");
        RunOne(Company("c") with { SourceIndustry = "Shell Companies" }).FailedRule.ShouldBe("shell-company");
        RunOne(Company("d") with { Region = HomeRegion.Japan }).FailedRule.ShouldBe("region");
        RunOne(Company("e") with { Region = HomeRegion.Japan }, Parameters with { Regions = [HomeRegion.Japan] }).Stage.ShouldBe(5);
    }

    [Fact]
    public void ShareClassesOfOneIssuer_AreOneCompany_RepresentedByTheOneWithAccountsThenTheBiggest()
    {
        var a = Company("a-class") with { IssuerLei = "LEI1", MarketCapEur = 500_000_000m };
        var b = Company("b-class") with { IssuerLei = "lei1", MarketCapEur = 900_000_000m };
        var c = Company("c-class") with { IssuerLei = "LEI1", MarketCapEur = 950_000_000m, Years = Years(2) }; // the biggest, but without the years

        var result = Run([a, b, c]);

        result["b-class"].Stage.ShouldBe(5);
        (result["a-class"].FailedRule, result["a-class"].FailedValue).ShouldBe(("share-class", "b-class"));
        result["c-class"].FailedRule.ShouldBe("share-class");
    }

    [Fact]
    public void ShareClassesWithoutALei_AreOneCompany_WhenTheyReadTheSameOfficialCompany()
    {
        var official = Guid.CreateVersion7();
        var a = Company("a-class") with { OfficialCompanyId = official, MarketCapEur = 500_000_000m };
        var b = Company("b-class") with { OfficialCompanyId = official, MarketCapEur = 900_000_000m };
        var other = Company("other") with { OfficialCompanyId = Guid.CreateVersion7() };
        var alone = Company("alone");

        var result = Run([a, b, other, alone]);

        result["b-class"].Stage.ShouldBe(5);
        (result["a-class"].FailedRule, result["a-class"].FailedValue).ShouldBe(("share-class", "b-class"));
        result["other"].Stage.ShouldBe(5);
        result["alone"].Stage.ShouldBe(5);
    }

    [Fact]
    public void TheLeiComesBeforeTheOfficialCompany_SoOneIssuerIsNeverSplit()
    {
        var official = Guid.CreateVersion7();
        var a = Company("a-class") with { IssuerLei = "LEI1", OfficialCompanyId = official, MarketCapEur = 500_000_000m };
        var b = Company("b-class") with { IssuerLei = "LEI1", OfficialCompanyId = Guid.CreateVersion7(), MarketCapEur = 900_000_000m };

        var result = Run([a, b]);

        result["b-class"].Stage.ShouldBe(5);
        result["a-class"].FailedRule.ShouldBe("share-class");
    }

    [Fact]
    public void AShareClassWithAStalePrice_DoesNotTakeTheCompanyWithIt()
    {
        var big = Company("a-class") with { IssuerLei = "LEI1", MarketCapEur = 900_000_000m, PriceAt = AsOf.AddDays(-30) };
        var small = Company("b-class") with { IssuerLei = "LEI1", MarketCapEur = 500_000_000m };

        var result = Run([big, small]);

        result["b-class"].Stage.ShouldBe(5);
        result["a-class"].FailedRule.ShouldBe("share-class");
    }

    [Fact]
    public void AccountsInAnotherCurrencyThanTheLatest_AreLeftOut()
    {
        var years = new List<MarketFundamentalYear> { Year(2022, y => y.Currency = "USD"), Year(2023), Year(2024), Year(2025) };

        RunOne(Company("a", years: years)).FailedRule.ShouldBe("few-years");
    }

    // ---- stage 1

    [Theory]
    [InlineData("financials", "banks", "excluded-financial")]
    [InlineData("financials", "insurance", "excluded-financial")]
    [InlineData("financials", null, "excluded-financial")]
    [InlineData("real_estate", "reits", "excluded-reit")]
    public void BanksInsurersOtherFinancialsAndReits_AreExcluded(string sector, string? industry, string rule)
    {
        var e = RunOne(Company("x", sector, industry));

        (e.Stage, e.Reason, e.FailedRule).ShouldBe((1, FunnelReason.Filter, rule));
    }

    [Fact]
    public void APropertyDeveloper_IsNotExcluded() => RunOne(Company("x", "real_estate", "real_estate_management")).Stage.ShouldBe(5);

    [Fact]
    public void AccountsOlderThanEighteenMonths_AreStale()
    {
        // As of 14 December 2026, eighteen months back is 14 June 2025.
        RunOne(Company("a", years: [Year(2022), Year(2023), Year(2024), Year(2025, y => y.PeriodEnd = new DateOnly(2025, 6, 14))])).Stage.ShouldBe(5);

        var stale = RunOne(Company("b", years: [Year(2022), Year(2023), Year(2024), Year(2025, y => y.PeriodEnd = new DateOnly(2025, 6, 13))]));
        (stale.Stage, stale.Reason, stale.FailedRule).ShouldBe((1, FunnelReason.Filter, "stale-accounts"));
    }

    // ---- stage 2: free cash flow

    private static List<MarketFundamentalYear> FcfYears(params decimal[] fcf) =>
        [.. fcf.Select((v, i) => Year(2026 - fcf.Length + i, y => y.SetFigure(FundamentalFigures.FreeCashFlow, v)))];

    [Theory]
    [InlineData(new[] { 80, 80, 80, -1 }, true)] // 3 of 4
    [InlineData(new[] { 80, 80, -1, -1 }, false)] // 2 of 4
    [InlineData(new[] { 80, 80, 80, 80, -1 }, true)] // 4 of 5
    [InlineData(new[] { 80, 80, 80, -1, -1 }, false)] // 3 of 5 needs 4
    [InlineData(new[] { 0, 80, 80, 80 }, true)] // zero is not positive, but 3 of 4 are
    public void FreeCashFlowMustBePositiveInThreeOfFourYears_OrFourOfFive(int[] fcf, bool passes)
    {
        var e = RunOne(Company("x", years: FcfYears([.. fcf.Select(v => (decimal)v)])));

        (e.Stage == 5).ShouldBe(passes);
        if (!passes)
        {
            (e.Stage, e.Reason, e.FailedRule).ShouldBe((2, FunnelReason.Filter, "fcf-positive"));
        }
    }

    [Fact]
    public void WithTooFewYearsOfFreeCashFlow_TheRuleCannotBeTested_ItIsData()
    {
        var years = Years(4, y => y.SetFigure(FundamentalFigures.FreeCashFlow, null));

        var e = RunOne(Company("x", years: years));

        (e.Stage, e.Reason, e.FailedRule).ShouldBe((2, FunnelReason.Data, "free-cash-flow"));
    }

    [Fact]
    public void FreeCashFlowIsOperatingCashFlowMinusCapex_WhenTheSourceGivesNone()
    {
        var years = Years(4, y =>
        {
            y.SetFigure(FundamentalFigures.FreeCashFlow, null);
            y.SetFigure(FundamentalFigures.OperatingCashFlow, 100m);
            y.SetFigure(FundamentalFigures.Capex, -30m);
        });

        var e = RunOne(Company("x", years: years));

        e.Stage.ShouldBe(5);
        e.Metrics!.Figures["freeCashFlow"].Value.ShouldBe(70m);
        e.Metrics.Figures["freeCashFlow"].Basis.ShouldBe("operating-cash-flow-minus-capex");
    }

    // ---- stage 2: debt

    private static FunnelEvaluation WithDebt(decimal totalDebt, decimal cash, decimal? ebitda, decimal? operatingIncome = 100m, decimal? depreciation = null) =>
        RunOne(Company("x", years: Years(4, y =>
        {
            y.SetFigure(FundamentalFigures.TotalDebt, totalDebt);
            y.SetFigure(FundamentalFigures.Cash, cash);
            y.SetFigure(FundamentalFigures.Ebitda, ebitda);
            y.SetFigure(FundamentalFigures.OperatingIncome, operatingIncome);
            y.SetFigure(FundamentalFigures.DepreciationAmortization, depreciation);
        })));

    [Fact]
    public void NetDebtOverEbitda_MustBeBelowThree()
    {
        WithDebt(399m, 100m, 100m).Stage.ShouldBe(5); // 2.99
        var three = WithDebt(400m, 100m, 100m); // exactly 3
        (three.Stage, three.Reason, three.FailedRule, three.FailedValue).ShouldBe((2, FunnelReason.Filter, "net-debt-ebitda", "3"));
    }

    [Fact]
    public void NetCashPasses_EvenWithoutAPositiveEbitda()
    {
        WithDebt(0m, 100m, -5m).Stage.ShouldBe(5);
        WithDebt(0m, 100m, null, operatingIncome: null).FailedRule.ShouldBe("operating-income"); // passes stage 2, then has no quality
    }

    [Fact]
    public void AnEbitdaThatIsNotPositive_WithNetDebt_Fails_AndAMissingOneIsData()
    {
        var zero = WithDebt(200m, 100m, 0m);
        (zero.Reason, zero.FailedRule).ShouldBe((FunnelReason.Filter, "net-debt-ebitda"));
        WithDebt(200m, 100m, -1m).Reason.ShouldBe(FunnelReason.Filter);

        var missing = WithDebt(200m, 100m, null);
        (missing.Stage, missing.Reason, missing.FailedRule).ShouldBe((2, FunnelReason.Data, "ebitda"));
    }

    [Fact]
    public void EbitdaIsOperatingIncomePlusDepreciation_WhenNotReported()
    {
        var e = WithDebt(250m, 100m, null, operatingIncome: 80m, depreciation: -20m); // 100 → 1.5

        e.Stage.ShouldBe(5);
        e.NetDebtEbitda.ShouldBe(1.5m);
        e.Metrics!.Figures["ebitda"].Basis.ShouldBe("operating-income-plus-depreciation");
    }

    // ---- stage 2: dilution

    private static FunnelEvaluation WithShares(decimal earlier, decimal latest) =>
        RunOne(Company("x", years: [Year(2022, y => y.SetFigure(FundamentalFigures.SharesOutstanding, earlier)), Year(2023), Year(2024), Year(2025, y => y.SetFigure(FundamentalFigures.SharesOutstanding, latest))]));

    [Fact]
    public void TheShareCountMayGrowTwoPercentAYear_NotMore()
    {
        WithShares(100m, 106.1208m).Stage.ShouldBe(5); // exactly 2 % a year for three years
        var over = WithShares(100m, 106.13m);
        (over.Stage, over.Reason, over.FailedRule).ShouldBe((2, FunnelReason.Filter, "dilution"));
        WithShares(100m, 80m).Stage.ShouldBe(5); // buybacks
    }

    [Fact]
    public void SharesOfDifferentBases_AreNeverCompared()
    {
        var years = new List<MarketFundamentalYear>
        {
            Year(2022, y => { y.SetFigure(FundamentalFigures.DilutedShares, 100m); y.SetFigure(FundamentalFigures.SharesOutstanding, null); }),
            Year(2023),
            Year(2024),
            Year(2025, y => y.SetFigure(FundamentalFigures.DilutedShares, null)),
        };

        var e = RunOne(Company("x", years: years));

        (e.Stage, e.Reason, e.FailedRule).ShouldBe((2, FunnelReason.Data, "shares"));
    }

    // ---- stage 3 and 4

    [Fact]
    public void AMissingOperatingIncome_IsDataAtStageThree()
    {
        var e = RunOne(Company("x", years: Years(4, y => y.SetFigure(FundamentalFigures.OperatingIncome, null))));

        (e.Stage, e.Reason, e.FailedRule).ShouldBe((3, FunnelReason.Data, "operating-income"));
    }

    [Fact]
    public void WithoutARateForTheMarketCapsCurrency_TheCompanyIsDroppedForData()
    {
        var e = RunOne(Company("x") with { MarketCap = 1_000_000_000m, MarketCapCurrency = "USD" });

        (e.Stage, e.Reason, e.FailedRule).ShouldBe((4, FunnelReason.Data, "fx"));
    }

    [Fact]
    public void MarketCapAndEnterpriseValue_AreStatedInTheCurrencyOfTheAccounts_AtThePricesDate()
    {
        // Accounts in dollars at 2 a euro: a cap of 1 billion euros is 2 billion dollars, so a free cash flow of 80 is a yield of 4e-8, and EV/EBITDA is (2e9 + 50) / 150.
        var years = Years(4, y => y.Currency = "USD");

        var e = RunOne(Company("x", years: years), fx: Rates("USD", 2m));

        e.Stage.ShouldBe(5);
        e.FcfYield.ShouldBe(0.00000004m);
        e.EvEbitda.ShouldBe(Math.Round(2_000_000_050m / 150m, 6));
    }

    [Fact]
    public void AnEbitdaThatIsNotPositive_WithNetCash_IsRankedLastOnEnterpriseValue()
    {
        var good = Company("good");
        var nocash = Company("nocash", years: Years(4, y =>
        {
            y.SetFigure(FundamentalFigures.TotalDebt, 0m);
            y.SetFigure(FundamentalFigures.Cash, 100m);
            y.SetFigure(FundamentalFigures.Ebitda, -5m);
        }));

        var result = Run([good, nocash]);

        result["nocash"].EvEbitda.ShouldBeNull();
        result["nocash"].EvEbitdaPct.ShouldBe(0m);
        result["good"].EvEbitdaPct.ShouldBe(100m);
    }
}
