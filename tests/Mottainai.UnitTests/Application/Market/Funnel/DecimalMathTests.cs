using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class DecimalMathTests
{
    [Theory]
    [InlineData("1.061208", 3, "1.02")]
    [InlineData("32", 5, "2")]
    [InlineData("2", 2, "1.41421356237310")]
    [InlineData("0.00001", 5, "0.1")]
    public void TheRootIsExactToFourteenPlaces(string x, int n, string expected) =>
        DecimalMath.Root(decimal.Parse(x, System.Globalization.CultureInfo.InvariantCulture), n).ShouldBe(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void TheRootOfAnythingButAPositiveNumber_IsNull()
    {
        DecimalMath.Root(0m, 2).ShouldBeNull();
        DecimalMath.Root(-4m, 2).ShouldBeNull();
        DecimalMath.Root(4m, 0).ShouldBeNull();
        DecimalMath.Sqrt(0m).ShouldBe(0m);
    }

    [Fact]
    public void AQuantileInterpolatesLinearly()
    {
        decimal[] sorted = [10m, 20m, 30m, 40m];

        DecimalMath.Quantile(sorted, 0.25m).ShouldBe(17.5m);
        DecimalMath.Quantile(sorted, 0.5m).ShouldBe(25m);
        DecimalMath.Quantile(sorted, 0.75m).ShouldBe(32.5m);
        DecimalMath.Quantile([7m], 0.5m).ShouldBe(7m);
    }

    [Fact]
    public void ThePowerOfAHugeNumberDoesNotThrow_ItIsNull() => DecimalMath.TryIntPow(1_000_000_000m, 5).ShouldBeNull();
}
