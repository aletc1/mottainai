using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market.Sources;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class YahooFundamentalsParserTests
{
    private static IReadOnlyList<FundamentalsYear> Years(string file)
    {
        using var document = MarketFixtures.Json("yahoo-fundamentals", file);

        return YahooFundamentalsParser.ParseSeries(document);
    }

    [Fact]
    public void FourDecemberYears_AreReadOldestFirst_InTheAccountsCurrency_WithTheirFigures()
    {
        var years = Years("timeseries-december.json");

        years.Select(y => y.PeriodEnd.Year).ShouldBe([2022, 2023, 2024, 2025]);
        years.ShouldAllBe(y => y.Currency == "EUR" && y.DebtIncludesLeases);
        years[3].Figures[FundamentalFigures.NetIncome].ShouldBe(130m);
        years[3].Figures[FundamentalFigures.Capex].ShouldBe(-53m); // as the source states it: Yahoo's capex is negative
        years[3].Figures[FundamentalFigures.SharesOutstanding].ShouldBe(1000003m);
    }

    [Fact]
    public void AFigureTheSourceDoesNotGive_IsMissing_NeverZero()
    {
        var years = Years("timeseries-december.json");

        // The four types Yahoo answers with an empty entry (INV-4 measured it on every symbol tried).
        foreach (var missing in new[] { FundamentalFigures.Revenue, FundamentalFigures.Ebitda, FundamentalFigures.EpsDiluted, FundamentalFigures.DilutedShares })
        {
            years.ShouldAllBe(y => !y.Figures.ContainsKey(missing));
        }

        // Total debt is stated for three of the four years: the first has none.
        years[0].Figures.ContainsKey(FundamentalFigures.TotalDebt).ShouldBeFalse();
        years[1].Figures[FundamentalFigures.TotalDebt].ShouldBe(800m);
    }

    [Fact]
    public void AMarchYearEnd_IsTheYearItEndsIn()
    {
        var years = Years("timeseries-march.json");

        years.Select(y => (y.PeriodEnd, FiscalYears.Of(y.PeriodEnd))).ShouldBe([(new DateOnly(2023, 3, 31), 2023), (new DateOnly(2024, 3, 31), 2024)]);
        years.ShouldAllBe(y => y.Currency == "JPY");
    }

    [Fact]
    public void FiguresOfOneYearWhoseEndsDriftByDays_StayOneYear()
    {
        // 30/31 December 2023 and 2/4 January 2025 are the ends of fiscal 2023 and 2024: no figure may start a year of its own.
        var years = Years("timeseries-drift.json");

        years.Count.ShouldBe(2);
        years[0].Figures.Keys.ShouldBe([FundamentalFigures.NetIncome, FundamentalFigures.TotalAssets], ignoreOrder: true);
        years[1].PeriodEnd.ShouldBe(new DateOnly(2025, 1, 4));
        FiscalYears.Of(years[1].PeriodEnd).ShouldBe(2024);
    }

    [Theory]
    [InlineData("2023-12-31", 2023)]
    [InlineData("2024-01-01", 2023)]
    [InlineData("2024-01-07", 2023)]
    [InlineData("2024-01-08", 2024)]
    [InlineData("2024-03-31", 2024)]
    [InlineData("2024-06-30", 2024)]
    public void TheFiscalYear_FollowsTheEndDate_WithAWeekOfJanuaryBelongingToTheYearBefore(string end, int year) =>
        FiscalYears.Of(DateOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(year);

    [Fact]
    public void ASymbolYahooDoesNotKnow_IsNotFound()
    {
        using var document = MarketFixtures.Json("yahoo-fundamentals", "timeseries-error.json");

        Should.Throw<MarketSourceException>(() => YahooFundamentalsParser.ParseSeries(document)).Code.ShouldBe("not-found");
    }

    [Fact]
    public void AnAnswerWithoutTheExpectedShape_IsASchemaChange()
    {
        using var document = MarketFixtures.Json("yahoo-fundamentals", "timeseries-schema.json");

        Should.Throw<MarketSourceException>(() => YahooFundamentalsParser.ParseSeries(document)).Code.ShouldBe("schema-changed");
    }

    [Fact]
    public void TheSnapshot_KeepsTheAccountsCurrencyApartFromTheQuotesCurrency()
    {
        using var document = MarketFixtures.Json("yahoo-fundamentals", "summary.json");

        var snapshot = YahooFundamentalsParser.ParseSummary(document);

        snapshot.MarketCapCurrency.ShouldBe("HKD");
        snapshot.FinancialCurrency.ShouldBe("CNY");
        snapshot.MarketCap.ShouldBe(12_000_000_000m);
        snapshot.EnterpriseValue.ShouldBe(14_500_000_000m);
        snapshot.TrailingPe.ShouldBe(14.2m);
        snapshot.Sector.ShouldBe("Industrials");
        snapshot.Industry.ShouldBe("Specialty Industrial Machinery");
        snapshot.LastFiscalYearEnd.ShouldBe(new DateOnly(2025, 12, 31));
        snapshot.NextEarningsDate.ShouldBe(new DateOnly(2026, 3, 18));
    }

    [Fact]
    public void ACapQuotedInPence_IsReturnedInPounds_WhenItIsPriceTimesShares()
    {
        using var document = MarketFixtures.Json("yahoo-fundamentals", "summary-pence.json");

        // 400 pence x 5,000,000 shares = 2,000,000,000 pence: the cap the fixture states, so it is in pence and becomes 20,000,000 pounds.
        var snapshot = YahooFundamentalsParser.ParseSummary(document);

        snapshot.MarketCapCurrency.ShouldBe("GBP");
        snapshot.MarketCap.ShouldBe(20_000_000m);
    }

    [Theory]
    [InlineData(2_000_000_000, "GBp", 400, 5_000_000, 20_000_000, "GBP")] // the cap is in pence (= price x shares): divided by 100
    [InlineData(20_000_000, "GBp", 400, 5_000_000, 20_000_000, "GBP")] // the cap is already in pounds: kept
    [InlineData(20_000_000, "GBp", null, null, 20_000_000, "GBP")] // no price or shares to check against: taken as the major unit
    [InlineData(500, "EUR", 4, 100, 500, "EUR")] // not a minor unit: untouched
    [InlineData(2_000_000_000, "ZAc", 400, 5_000_000, 20_000_000, "ZAR")]
    public void ToMajorUnit_ChecksAMinorUnitCapAgainstPriceTimesShares(long cap, string currency, int? price, int? shares, long expected, string expectedCurrency)
    {
        var (value, unit) = YahooFundamentalsParser.ToMajorUnit(cap, currency, price, shares);

        value.ShouldBe(expected);
        unit.ShouldBe(expectedCurrency);
    }

    [Fact]
    public void ASummaryThatIsNotThere_GivesAnEmptySnapshot()
    {
        using var document = MarketFixtures.Json("yahoo-fundamentals", "summary-none.json");

        var snapshot = YahooFundamentalsParser.ParseSummary(document);

        snapshot.MarketCap.ShouldBeNull();
        snapshot.Sector.ShouldBeNull();
    }
}
