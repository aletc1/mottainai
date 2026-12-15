using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.UnitTests.Application.Market.Official;

/// <summary>The builder over ESEF facts (INV-5 part B): the IFRS map, the flagged fallbacks and the date basis. All numbers are invented.</summary>
public class OfficialIfrsBuilderTests
{
    private static readonly FxTable NoRates = new([]);

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private sealed class Facts
    {
        private readonly Dictionary<string, List<OfficialFact>> _facts = new(StringComparer.Ordinal);

        public Facts Flow(string concept, int year, decimal value, string report, DateOnly filed, string basis = "published", string unit = "EUR")
        {
            Add(concept, new OfficialFact(D(year, 1, 1), D(year, 12, 31), value, unit, report, OfficialYearsBuilder.EsefForm, filed, basis));

            return this;
        }

        public Facts Instant(string concept, int year, decimal value, string report, DateOnly filed, string basis = "published", string unit = "EUR")
        {
            Add(concept, new OfficialFact(null, D(year, 12, 31), value, unit, report, OfficialYearsBuilder.EsefForm, filed, basis));

            return this;
        }

        private void Add(string concept, OfficialFact fact)
        {
            if (!_facts.TryGetValue(concept, out var list))
            {
                _facts[concept] = list = [];
            }

            list.Add(fact);
        }

        public CompanyFacts Build() => new(_facts.ToDictionary(f => f.Key, f => (IReadOnlyList<OfficialFact>)f.Value, StringComparer.Ordinal), false, true);
    }

    private static OfficialAccounts Build(Facts facts, ConceptMap? map = null) => OfficialYearsBuilder.Build(facts.Build(), map ?? ConceptMap.Ifrs, NoRates);

    [Fact]
    public void TheIfrsMap_HasEveryFigureTheBuilderReads()
    {
        foreach (var name in new[] { "revenue", "grossProfit", "operatingIncome", "netIncome", "epsDiluted", "operatingCashFlow", "capex", "cash", "dilutedShares", "sharesOutstanding", "totalAssets", "equity", "interestExpense", "depreciationAmortization", "dividendsPaid", "debtNoncurrent", "debtCurrentTotal", "debtCurrentPart", "shortTermBorrowings", "debtTotalFallback", "debtWithLeasesFallback", "operatingLeaseLiability", "financeLeaseLiability", "publicFloat", "profitBeforeTax", "financeCosts", "netIncomeOwners" })
        {
            ConceptMap.Ifrs.Has(name).ShouldBeTrue(name);
        }

        ConceptMap.Ifrs.Ifrs18BreakFrom.ShouldBe(2027);
        ConceptMap.Ifrs.Figure("depreciationAmortization").Candidates[^1].Flag.ShouldBe("depreciation-only");
    }

    [Fact]
    public void AReportOfTwoYears_GivesTwoFiscalYears_InTheCurrencyOfTheReport_WithItsFormAndDateBasis()
    {
        var filed = D(2026, 4, 30);
        var facts = new Facts()
            .Flow("ifrs-full:Revenue", 2025, 1_200m, "esef:1", filed).Flow("ifrs-full:Revenue", 2024, 1_000m, "esef:1", filed)
            .Flow("ifrs-full:ProfitLoss", 2025, 120m, "esef:1", filed).Flow("ifrs-full:ProfitLoss", 2024, 100m, "esef:1", filed)
            .Instant("ifrs-full:Assets", 2025, 5_000m, "esef:1", filed).Instant("ifrs-full:Assets", 2024, 4_800m, "esef:1", filed);

        var accounts = Build(facts);

        accounts.Current.Select(v => v.FiscalYear).ShouldBe([2024, 2025]);
        var last = accounts.Current[^1];
        (last.Currency, last.Form, last.DateBasis, last.FiledOn, last.Accession).ShouldBe(("EUR", "ESEF", "published", filed, "esef:1"));
        last.Figures[FundamentalFigures.Revenue].ShouldBe(1_200m);
        accounts.PendingIfrsMap.ShouldBeFalse();
    }

    [Fact]
    public void WhenOnlyTheRegisterAddedTheReport_TheDateIsMarkedConservative()
    {
        var facts = new Facts().Flow("ifrs-full:Revenue", 2025, 1_200m, "esef:2", D(2026, 9, 1), basis: "date-added");

        Build(facts).Current.Single().DateBasis.ShouldBe("date-added");
    }

    [Fact]
    public void Debt_IsNonCurrentPlusCurrentBorrowings_AndLeasesStayApart()
    {
        var filed = D(2026, 4, 30);
        var facts = new Facts()
            .Flow("ifrs-full:Revenue", 2025, 1_200m, "esef:1", filed)
            .Instant("ifrs-full:Assets", 2025, 5_000m, "esef:1", filed)
            .Instant("ifrs-full:NoncurrentPortionOfNoncurrentBorrowings", 2025, 300m, "esef:1", filed)
            .Instant("ifrs-full:CurrentBorrowingsAndCurrentPortionOfNoncurrentBorrowings", 2025, 80m, "esef:1", filed)
            .Instant("ifrs-full:NoncurrentLeaseLiabilities", 2025, 40m, "esef:1", filed)
            .Instant("ifrs-full:CurrentLeaseLiabilities", 2025, 10m, "esef:1", filed)
            .Instant("ifrs-full:CashAndCashEquivalents", 2025, 100m, "esef:1", filed);

        var year = Build(facts).Current.Single();

        year.Figures[FundamentalFigures.TotalDebt].ShouldBe(380m);
        year.Figures[FundamentalFigures.LeaseObligations].ShouldBe(50m);
        year.Figures[FundamentalFigures.NetDebt].ShouldBe(280m);
        year.DebtIncludesLeases.ShouldBeFalse();
    }

    [Fact]
    public void WithoutAnOperatingResult_ItIsProfitBeforeTaxPlusFinanceCosts_Flagged_AndATaggedOneIsNeverReplaced()
    {
        var filed = D(2026, 4, 30);
        var without = new Facts()
            .Flow("ifrs-full:ProfitLossBeforeTax", 2025, 150m, "esef:1", filed).Flow("ifrs-full:FinanceCosts", 2025, 30m, "esef:1", filed)
            .Flow("ifrs-full:Revenue", 2025, 1_200m, "esef:1", filed);

        var year = Build(without).Current.Single();

        year.Figures[FundamentalFigures.OperatingIncome].ShouldBe(180m);
        year.Notes[FundamentalFigures.OperatingIncome].Flags.ShouldBe(["fallback", "derived"], ignoreOrder: true);

        var tagged = new Facts()
            .Flow("ifrs-full:ProfitLossFromOperatingActivities", 2025, 170m, "esef:1", filed)
            .Flow("ifrs-full:ProfitLossBeforeTax", 2025, 150m, "esef:1", filed).Flow("ifrs-full:FinanceCosts", 2025, 30m, "esef:1", filed);

        var taggedYear = Build(tagged).Current.Single();
        taggedYear.Figures[FundamentalFigures.OperatingIncome].ShouldBe(170m);
        taggedYear.Notes[FundamentalFigures.OperatingIncome].Flags.ShouldBeEmpty();
    }

    [Fact]
    public void WithoutAShareCount_ItIsTheOwnersNetIncomeOverDilutedEps_Flagged()
    {
        var filed = D(2026, 4, 30);
        var facts = new Facts()
            .Flow("ifrs-full:ProfitLoss", 2025, 130m, "esef:1", filed)
            .Flow("ifrs-full:ProfitLossAttributableToOwnersOfParent", 2025, 120m, "esef:1", filed)
            .Flow("ifrs-full:DilutedEarningsLossPerShare", 2025, 2.40m, "esef:1", filed, unit: "EUR/shares");

        var year = Build(facts).Current.Single();

        year.Figures[FundamentalFigures.DilutedShares].ShouldBe(50m);
        year.Notes[FundamentalFigures.DilutedShares].Flags.ShouldBe(["derived", "net-income-over-eps"], ignoreOrder: true);
        year.Figures[FundamentalFigures.EpsDiluted].ShouldBe(2.40m);
    }

    [Fact]
    public void FromTheYearIfrs18Applies_TheOperatingResultCarriesTheBreakFlag()
    {
        var filed = D(2028, 4, 30);
        var facts = new Facts()
            .Flow("ifrs-full:ProfitLossFromOperatingActivities", 2026, 170m, "esef:1", D(2027, 4, 30))
            .Flow("ifrs-full:ProfitLossFromOperatingActivities", 2027, 180m, "esef:2", filed)
            .Flow("ifrs-full:Revenue", 2027, 1_300m, "esef:2", filed)
            .Flow("ifrs-full:Revenue", 2026, 1_250m, "esef:1", D(2027, 4, 30));

        var years = Build(facts).Current.ToDictionary(v => v.FiscalYear);

        years[2026].Notes[FundamentalFigures.OperatingIncome].Flags.ShouldBeEmpty();
        years[2027].Notes[FundamentalFigures.OperatingIncome].Flags.ShouldContain("ifrs18-break");
    }

    [Fact]
    public void AnIssuersOwnConcept_IsReadFirstWhenAPersonNamedIt_AndOnlyThen()
    {
        var filed = D(2026, 4, 30);
        var facts = new Facts()
            .Flow("acme:OperatingResult", 2025, 190m, "esef:1", filed)
            .Flow("ifrs-full:ProfitLossBeforeTax", 2025, 150m, "esef:1", filed).Flow("ifrs-full:FinanceCosts", 2025, 30m, "esef:1", filed);

        Build(facts).Current.Single().Figures[FundamentalFigures.OperatingIncome].ShouldBe(180m);

        var mapped = ConceptMap.Ifrs.WithExtensions([("operatingIncome", "acme:OperatingResult")]);
        var year = Build(facts, mapped).Current.Single();
        year.Figures[FundamentalFigures.OperatingIncome].ShouldBe(190m);
        year.Notes[FundamentalFigures.OperatingIncome].Flags.ShouldBe(["extension"]);
        mapped.ConceptSet.ShouldContain("acme:OperatingResult");
        ConceptMap.Ifrs.ConceptSet.ShouldNotContain("acme:OperatingResult");
    }

    [Fact]
    public void TheExtensionMapShippedIsEmpty_AndAnEntryIsFoundByTheIssuersLei()
    {
        EsefExtensionMap.Current.For("ABCDEFGHIJKLMNOPQR12").ShouldBeEmpty();

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("""{"version":"1","entries":[{"lei":"abcdefghijklmnopqr12","figure":"operatingIncome","concept":"acme:Result"},{"lei":"","figure":"x","concept":"nope"}]}"""));
        var map = EsefExtensionMap.Parse(stream);

        map.For("ABCDEFGHIJKLMNOPQR12").ShouldBe([("operatingIncome", "acme:Result")]);
    }
}
