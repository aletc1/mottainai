using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Official;

public class OfficialYearsBuilderTests
{
    private const string Revenue = "us-gaap:Revenues";
    private const string Assets = "us-gaap:Assets";
    private static readonly ConceptMap Map = ConceptMap.UsGaap;
    private static readonly FxTable NoRates = new([]);

    private static OfficialAccounts Build(FactBuilder facts, FxTable? fx = null, int maxYears = OfficialYearsBuilder.MaxYears) =>
        OfficialYearsBuilder.Build(facts.Build(), Map, fx ?? NoRates, maxYears);

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    [Fact]
    public void TheConceptMap_HasEveryFigureTheBuilderReads_AndEveryDebtPiece()
    {
        foreach (var name in new[] { "revenue", "grossProfit", "operatingIncome", "netIncome", "epsDiluted", "operatingCashFlow", "capex", "cash", "dilutedShares", "sharesOutstanding", "totalAssets", "equity", "interestExpense", "pretaxIncome", "incomeTaxExpense", "depreciationAmortization", "dividendsPaid", "debtNoncurrent", "debtCurrentTotal", "debtCurrentPart", "shortTermBorrowings", "debtTotalFallback", "debtWithLeasesFallback", "operatingLeaseLiability", "financeLeaseLiability", "publicFloat" })
        {
            Map.Figure(name).Candidates.ShouldNotBeEmpty(name);
        }

        Map.Figure("depreciationAmortization").Candidates[^1].Flag.ShouldBe("depreciation-only");
    }

    [Fact]
    public void PretaxIncomeAndIncomeTax_AreReadFromTheirConcepts_SoTheEffectiveRateCanBeWorkedOut()
    {
        var facts = new FactBuilder()
            .Flow(Revenue, D(2023, 12, 31), 1000m, "0001-24-000001", "2024-02-20")
            .Flow("us-gaap:IncomeLossFromContinuingOperationsBeforeIncomeTaxesExtraordinaryItemsNoncontrollingInterest", D(2023, 12, 31), 200m, "0001-24-000001", "2024-02-20")
            .Flow("us-gaap:IncomeTaxExpenseBenefit", D(2023, 12, 31), 44m, "0001-24-000001", "2024-02-20");

        var year = Build(facts).Current.Single();

        year.Figures[FundamentalFigures.PretaxIncome].ShouldBe(200m);
        year.Figures[FundamentalFigures.IncomeTaxExpense].ShouldBe(44m);
    }

    [Fact]
    public void AYear_IsCountedByItsEndDateAndLength_NotByTheFilingsFiscalYear_AndAQuarterInsideTheTenKIsIgnored()
    {
        var facts = new FactBuilder()
            .Flow(Revenue, D(2023, 9, 30), 1000m, "0001-23-000001", "2023-11-10")
            .Flow(Revenue, D(2022, 9, 30), 900m, "0001-23-000001", "2023-11-10")
            // A three-month fact tagged as in a 10-K: not a year.
            .Flow(Revenue, D(2023, 9, 30), 260m, "0001-23-000001", "2023-11-10", days: 90)
            // A year-to-date fact from a 10-Q is not an annual form, so it is not read.
            .Flow(Revenue, D(2024, 3, 31), 500m, "0001-24-000009", "2024-05-02", form: "10-Q", days: 181)
            .Instant(Assets, D(2023, 9, 30), 5000m, "0001-23-000001", "2023-11-10");

        var accounts = Build(facts);

        accounts.Current.Select(v => (v.FiscalYear, v.PeriodEnd)).ShouldBe([(2022, D(2022, 9, 30)), (2023, D(2023, 9, 30))]);
        accounts.Current[^1].Figures[FundamentalFigures.Revenue].ShouldBe(1000m);
        accounts.Current[^1].Figures[FundamentalFigures.TotalAssets].ShouldBe(5000m);
        accounts.Current[^1].Currency.ShouldBe("USD");
    }

    [Fact]
    public void A52Or53WeekYear_KeepsItsFiscalYearWhateverDriftItsEndDateShows()
    {
        var facts = new FactBuilder()
            .Flow(Revenue, D(2023, 1, 1), 100m, "0001-23-000001", "2023-02-20", days: 364)
            .Flow(Revenue, D(2021, 12, 26), 90m, "0001-22-000001", "2022-02-20", days: 364)
            .Flow(Revenue, D(2023, 12, 31), 110m, "0001-24-000001", "2024-02-20", days: 364);

        Build(facts).Current.Select(v => v.FiscalYear).ShouldBe([2021, 2022, 2023]);
    }

    [Fact]
    public void ARestatedYear_KeepsBothVersions_EachWithTheFilingThatStatedIt_AndTheLatestIsCurrent()
    {
        var facts = new FactBuilder()
            .Flow(Revenue, D(2021, 12, 31), 1180m, "0001-22-000001", "2022-02-15")
            .Flow(Revenue, D(2021, 12, 31), 1165m, "0001-23-000001", "2023-02-14")
            .Flow(Revenue, D(2022, 12, 31), 1300m, "0001-23-000001", "2023-02-14");

        var accounts = Build(facts);

        var versions = accounts.Versions.Where(v => v.FiscalYear == 2021).ToList();
        versions.Select(v => (v.FiledOn, v.Figures[FundamentalFigures.Revenue])).ShouldBe([(D(2022, 2, 15), 1180m), (D(2023, 2, 14), 1165m)]);
        accounts.Current.Single(v => v.FiscalYear == 2021).Accession.ShouldBe("0001-23-000001");
        // The first value is the one that was public until the restatement.
        versions.Last(v => v.FiledOn <= D(2022, 12, 31)).Figures[FundamentalFigures.Revenue].ShouldBe(1180m);
    }

    [Fact]
    public void ARepeatedUnchangedYear_IsNotANewVersion()
    {
        var facts = new FactBuilder()
            .Flow(Revenue, D(2021, 12, 31), 1180m, "0001-22-000001", "2022-02-15")
            .Flow(Revenue, D(2021, 12, 31), 1180m, "0001-23-000001", "2023-02-14")
            .Flow(Revenue, D(2022, 12, 31), 1300m, "0001-23-000001", "2023-02-14");

        var accounts = Build(facts);

        accounts.Versions.Count(v => v.FiscalYear == 2021).ShouldBe(1);
        accounts.Versions.Single(v => v.FiscalYear == 2021).FiledOn.ShouldBe(D(2022, 2, 15));
    }

    [Fact]
    public void SameDayFilings_AreOrderedByAccession()
    {
        var facts = new FactBuilder()
            .Flow(Revenue, D(2022, 12, 31), 100m, "0001-23-000005", "2023-02-14")
            .Flow(Revenue, D(2022, 12, 31), 101m, "0001-23-000009", "2023-02-14", form: "10-K/A");

        Build(facts).Current.Single().Figures[FundamentalFigures.Revenue].ShouldBe(101m);
    }

    [Fact]
    public void Debt_IsTheSumOfItsComponents_AndLeasesStayApart()
    {
        var end = D(2022, 12, 31);
        var facts = new FactBuilder()
            .Flow(Revenue, end, 100m, "a", "2023-02-01")
            .Instant("us-gaap:LongTermDebtNoncurrent", end, 300m, "a", "2023-02-01")
            .Instant("us-gaap:LongTermDebtCurrent", end, 40m, "a", "2023-02-01")
            .Instant("us-gaap:ShortTermBorrowings", end, 10m, "a", "2023-02-01")
            .Instant("us-gaap:OperatingLeaseLiability", end, 70m, "a", "2023-02-01")
            .Instant("us-gaap:CashAndCashEquivalentsAtCarryingValue", end, 120m, "a", "2023-02-01");

        var year = Build(facts).Current.Single();

        year.Figures[FundamentalFigures.TotalDebt].ShouldBe(350m);
        year.Figures[FundamentalFigures.LeaseObligations].ShouldBe(70m);
        year.Figures[FundamentalFigures.NetDebt].ShouldBe(230m);
        year.DebtIncludesLeases.ShouldBeFalse();
        year.Notes[FundamentalFigures.TotalDebt].Flags.ShouldContain("sum-of-components");
    }

    [Fact]
    public void TotalCurrentDebt_IsNotCountedTwiceWithItsParts()
    {
        var end = D(2022, 12, 31);
        var facts = new FactBuilder()
            .Flow(Revenue, end, 100m, "a", "2023-02-01")
            .Instant("us-gaap:LongTermDebtNoncurrent", end, 300m, "a", "2023-02-01")
            .Instant("us-gaap:DebtCurrent", end, 50m, "a", "2023-02-01")
            .Instant("us-gaap:LongTermDebtCurrent", end, 40m, "a", "2023-02-01")
            .Instant("us-gaap:ShortTermBorrowings", end, 10m, "a", "2023-02-01");

        Build(facts).Current.Single().Figures[FundamentalFigures.TotalDebt].ShouldBe(350m);
    }

    [Fact]
    public void WithNoComponent_ATotalTagIsUsed_AndLeasesIncludedIsSaid()
    {
        var end = D(2022, 12, 31);
        var plain = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01").Instant("us-gaap:LongTermDebt", end, 500m, "a", "2023-02-01");
        var withLeases = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01").Instant("us-gaap:LongTermDebtAndCapitalLeaseObligations", end, 650m, "a", "2023-02-01");

        var one = Build(plain).Current.Single();
        one.Figures[FundamentalFigures.TotalDebt].ShouldBe(500m);
        one.DebtIncludesLeases.ShouldBeFalse();
        var two = Build(withLeases).Current.Single();
        two.Figures[FundamentalFigures.TotalDebt].ShouldBe(650m);
        two.DebtIncludesLeases.ShouldBeTrue();
        two.Notes[FundamentalFigures.TotalDebt].Flags.ShouldContain("includes-leases");
    }

    [Fact]
    public void AMissingDebt_IsZeroOnlyWhenTheBalanceSheetIsThere_AndSaysInferred()
    {
        var end = D(2022, 12, 31);
        var withSheet = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01").Instant(Assets, end, 900m, "a", "2023-02-01");
        var withoutSheet = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01");

        var inferred = Build(withSheet).Current.Single();
        inferred.Figures[FundamentalFigures.TotalDebt].ShouldBe(0m);
        inferred.Notes[FundamentalFigures.TotalDebt].Flags.ShouldContain("inferred");
        Build(withoutSheet).Current.Single().Figures.ShouldNotContainKey(FundamentalFigures.TotalDebt);
    }

    [Fact]
    public void MissingDividends_AreZeroOnlyWhenTheCashFlowStatementIsThere()
    {
        var end = D(2022, 12, 31);
        var withCashFlow = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01").Flow("us-gaap:NetCashProvidedByUsedInOperatingActivities", end, 30m, "a", "2023-02-01");
        var without = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01");
        var paid = new FactBuilder().Flow(Revenue, end, 100m, "a", "2023-02-01").Flow("us-gaap:PaymentsOfDividends", end, 12m, "a", "2023-02-01");

        var zero = Build(withCashFlow).Current.Single();
        zero.Figures[FundamentalFigures.DividendsPaid].ShouldBe(0m);
        zero.Notes[FundamentalFigures.DividendsPaid].Flags.ShouldContain("inferred");
        Build(without).Current.Single().Figures.ShouldNotContainKey(FundamentalFigures.DividendsPaid);
        Build(paid).Current.Single().Figures[FundamentalFigures.DividendsPaid].ShouldBe(12m);
    }

    [Fact]
    public void EbitdaAndFreeCashFlow_AreDerived_AndPlainDepreciationIsFlagged()
    {
        var end = D(2022, 12, 31);
        var facts = new FactBuilder()
            .Flow("us-gaap:OperatingIncomeLoss", end, 200m, "a", "2023-02-01")
            .Flow("us-gaap:Depreciation", end, 30m, "a", "2023-02-01")
            .Flow("us-gaap:NetCashProvidedByUsedInOperatingActivities", end, 260m, "a", "2023-02-01")
            .Flow("us-gaap:PaymentsToAcquirePropertyPlantAndEquipment", end, 80m, "a", "2023-02-01");

        var year = Build(facts).Current.Single();

        year.Figures[FundamentalFigures.Ebitda].ShouldBe(230m);
        year.Notes[FundamentalFigures.Ebitda].Flags.ShouldBe(["depreciation-only", "derived"], ignoreOrder: true);
        year.Figures[FundamentalFigures.FreeCashFlow].ShouldBe(180m);
    }

    [Fact]
    public void AFirstChoiceConcept_BeatsALaterOne_AndAFallbackIsFlagged()
    {
        var end = D(2022, 12, 31);
        var facts = new FactBuilder()
            .Flow("us-gaap:RevenueFromContractWithCustomerExcludingAssessedTax", end, 500m, "a", "2023-02-01")
            .Flow(Revenue, end, 999m, "a", "2023-02-01")
            .Flow("us-gaap:WeightedAverageNumberOfSharesOutstandingBasic", end, 100m, "a", "2023-02-01", unit: "shares");

        var year = Build(facts).Current.Single();

        year.Figures[FundamentalFigures.Revenue].ShouldBe(500m);
        year.Figures[FundamentalFigures.DilutedShares].ShouldBe(100m);
        year.Notes[FundamentalFigures.DilutedShares].Flags.ShouldContain("basic-shares");
    }

    [Fact]
    public void AnotherCurrency_IsTheYearsCurrency_AndOtherFiguresAreConvertedAtThePeriodEnd()
    {
        var end = D(2022, 12, 31);
        var fx = new FxTable([new FxRate { RateDate = end, Currency = "CNY", EurRate = 7m, Source = "ecb" }, new FxRate { RateDate = end, Currency = "USD", EurRate = 1.05m, Source = "ecb" }]);
        var facts = new FactBuilder()
            .Flow(Revenue, end, 700m, "a", "2023-02-01", unit: "CNY")
            .Flow("us-gaap:OperatingIncomeLoss", end, 105m, "a", "2023-02-01", unit: "USD");

        var year = Build(facts, fx).Current.Single();

        year.Currency.ShouldBe("CNY");
        year.Figures[FundamentalFigures.Revenue].ShouldBe(700m);
        // 105 USD is 100 EUR, which is 700 CNY.
        year.Figures[FundamentalFigures.OperatingIncome].ShouldBe(700m);
        year.Notes[FundamentalFigures.OperatingIncome].Flags.ShouldContain("converted");
        year.Notes[FundamentalFigures.OperatingIncome].Unit.ShouldBe("USD");
    }

    [Fact]
    public void AFigureInACurrencyWithNoRate_IsMissing_NotGuessed()
    {
        var end = D(2022, 12, 31);
        var facts = new FactBuilder().Flow(Revenue, end, 700m, "a", "2023-02-01", unit: "USD").Flow("us-gaap:NetIncomeLoss", end, 50m, "a", "2023-02-01", unit: "XYZ");

        Build(facts).Current.Single().Figures.ShouldNotContainKey(FundamentalFigures.NetIncome);
    }

    [Fact]
    public void AtMostTenFiscalYears_AreKept_TheLatestOnes()
    {
        var facts = new FactBuilder();
        for (var year = 2008; year <= 2022; year++)
        {
            facts.Flow(Revenue, D(year, 12, 31), 100m + year, $"acc-{year}", $"{year + 1}-02-10");
        }

        var accounts = Build(facts);

        accounts.Current.Select(v => v.FiscalYear).ShouldBe(Enumerable.Range(2013, 10));
    }

    [Fact]
    public void ACompanyThatReportsIfrsOnly_HasNoYears_AndIsPendingTheIfrsMap()
    {
        var facts = new FactBuilder { UsGaap = false, Ifrs = true };

        var accounts = Build(facts);

        accounts.Versions.ShouldBeEmpty();
        accounts.PendingIfrsMap.ShouldBeTrue();
    }

    [Fact]
    public void ThePublicFloat_IsTheLatestValueStated_InItsOwnUnit()
    {
        var facts = new FactBuilder()
            .Instant("dei:EntityPublicFloat", D(2021, 6, 30), 4_000m, "a", "2022-02-01")
            .Instant("dei:EntityPublicFloat", D(2022, 6, 30), 5_500m, "b", "2023-02-01");

        var accounts = Build(facts);

        accounts.PublicFloat.ShouldBe(new PublicFloat(5_500m, "USD", D(2022, 6, 30)));
    }

    [Fact]
    public void TheSameFacts_GiveTheSameVersions_WhateverTheirOrder()
    {
        var one = new FactBuilder()
            .Flow(Revenue, D(2021, 12, 31), 1180m, "0001-22-000001", "2022-02-15")
            .Flow(Revenue, D(2021, 12, 31), 1165m, "0001-23-000001", "2023-02-14")
            .Flow(Revenue, D(2022, 12, 31), 1300m, "0001-23-000001", "2023-02-14");
        var two = new FactBuilder()
            .Flow(Revenue, D(2022, 12, 31), 1300m, "0001-23-000001", "2023-02-14")
            .Flow(Revenue, D(2021, 12, 31), 1165m, "0001-23-000001", "2023-02-14")
            .Flow(Revenue, D(2021, 12, 31), 1180m, "0001-22-000001", "2022-02-15");

        Build(one).Versions.Select(v => (v.FiscalYear, v.Accession, v.Figures[FundamentalFigures.Revenue])).ShouldBe(Build(two).Versions.Select(v => (v.FiscalYear, v.Accession, v.Figures[FundamentalFigures.Revenue])));
    }
}
