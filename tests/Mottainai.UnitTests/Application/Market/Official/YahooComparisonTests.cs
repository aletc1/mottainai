using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Official;

public class YahooComparisonTests
{
    private static MarketFundamentalYear Year(string source, int fiscalYear, string currency, params (string Figure, decimal Value)[] figures)
    {
        var y = new MarketFundamentalYear { FiscalYear = fiscalYear, PeriodEnd = new DateOnly(fiscalYear, 12, 31), Currency = currency, Source = source };
        foreach (var (figure, value) in figures)
        {
            y.SetFigure(figure, value);
        }

        return y;
    }

    [Fact]
    public void ThePairsWithinTwoPercent_AreCounted_PerFigure_AndTheWorstComeFirst()
    {
        var result = YahooComparison.Compare(
        [
            ("a", Year("yahoo-fundamentals", 2024, "USD", (FundamentalFigures.NetIncome, 101m), (FundamentalFigures.OperatingIncome, 150m)), Year("sec", 2024, "USD", (FundamentalFigures.NetIncome, 100m), (FundamentalFigures.OperatingIncome, 100m))),
            ("b", Year("yahoo-fundamentals", 2024, "USD", (FundamentalFigures.NetIncome, 90m)), Year("sec", 2024, "USD", (FundamentalFigures.NetIncome, 100m))),
        ]);

        result.Figures.Single(f => f.Figure == FundamentalFigures.NetIncome).ShouldBe(new FigureAgreement(FundamentalFigures.NetIncome, 2, 1));
        result.Figures.Single(f => f.Figure == FundamentalFigures.OperatingIncome).ShouldBe(new FigureAgreement(FundamentalFigures.OperatingIncome, 1, 0));
        result.Worst[0].ShouldBe(new FigureDifference("a", 2024, FundamentalFigures.OperatingIncome, 0.5m));
        result.Worst.Count.ShouldBe(3);
    }

    [Fact]
    public void AnotherCurrency_AnotherYear_AndTheDebtFigures_AreNotCompared()
    {
        var result = YahooComparison.Compare(
        [
            ("a", Year("yahoo-fundamentals", 2024, "EUR", (FundamentalFigures.NetIncome, 100m)), Year("sec", 2024, "USD", (FundamentalFigures.NetIncome, 100m))),
            ("b", Year("yahoo-fundamentals", 2023, "USD", (FundamentalFigures.NetIncome, 100m)), Year("sec", 2024, "USD", (FundamentalFigures.NetIncome, 100m))),
            ("c", Year("yahoo-fundamentals", 2024, "USD", (FundamentalFigures.NetDebt, 100m), (FundamentalFigures.TotalDebt, 5m)), Year("sec", 2024, "USD", (FundamentalFigures.NetDebt, 1m), (FundamentalFigures.TotalDebt, 9m))),
        ]);

        result.Figures.ShouldBeEmpty();
        result.Worst.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(5, 0, 1)]
    [InlineData(-102, -100, 0.02)]
    public void TheRelativeDifference_IsOverTheOfficialValue_AndAZeroNeverDividesByZero(double yahoo, double official, double expected) =>
        YahooComparison.Relative((decimal)yahoo, (decimal)official).ShouldBe((decimal)expected);

    [Fact]
    public void MoneyPaidOut_IsComparedBySize_BecauseYahooStoresItNegativeAndTheSecPositive()
    {
        var result = YahooComparison.Compare(
        [
            ("a", Year("yahoo-fundamentals", 2024, "USD", (FundamentalFigures.Capex, -500m), (FundamentalFigures.DividendsPaid, -20m), (FundamentalFigures.NetIncome, -10m)),
                  Year("sec", 2024, "USD", (FundamentalFigures.Capex, 500m), (FundamentalFigures.DividendsPaid, 20m), (FundamentalFigures.NetIncome, 10m))),
        ]);

        result.Figures.Single(f => f.Figure == FundamentalFigures.Capex).Within.ShouldBe(1);
        result.Figures.Single(f => f.Figure == FundamentalFigures.DividendsPaid).Within.ShouldBe(1);
        // A sign that really differs, on a figure that has one, is still a difference.
        result.Figures.Single(f => f.Figure == FundamentalFigures.NetIncome).Within.ShouldBe(0);
    }

    [Fact]
    public void ThereAreAtMostFiveWorstDifferences()
    {
        var pairs = Enumerable.Range(0, 10).Select(i => ($"k{i}", Year("yahoo-fundamentals", 2024, "USD", (FundamentalFigures.NetIncome, 100m + i)), Year("sec", 2024, "USD", (FundamentalFigures.NetIncome, 100m)))).ToList();

        var result = YahooComparison.Compare(pairs);

        result.Worst.Select(w => w.InstrumentKey).ShouldBe(["k9", "k8", "k7", "k6", "k5"]);
    }
}
