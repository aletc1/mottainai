using Mottainai.Web.Domain.Accounts;

namespace Mottainai.UnitTests.Domain.Accounts;

public class HolderSharesTests
{
    private static readonly Guid A = Guid.CreateVersion7();
    private static readonly Guid B = Guid.CreateVersion7();
    private static readonly Guid C = Guid.CreateVersion7();

    [Fact]
    public void Validate_AcceptsASingleHolderWithAllOfTheAccount()
    {
        Should.NotThrow(() => HolderShares.Validate([(A, 1m)]));
    }

    [Fact]
    public void Validate_AcceptsASplitThatSumsToOne()
    {
        Should.NotThrow(() => HolderShares.Validate([(A, 0.6m), (B, 0.4m)]));
    }

    [Theory]
    [InlineData("0.5", "0.4")]
    [InlineData("0.6", "0.6")]
    public void Validate_RejectsSharesThatDoNotSumToOne(string first, string second)
    {
        var shares = new[] { (A, decimal.Parse(first, System.Globalization.CultureInfo.InvariantCulture)), (B, decimal.Parse(second, System.Globalization.CultureInfo.InvariantCulture)) };

        Should.Throw<ArgumentException>(() => HolderShares.Validate(shares));
    }

    [Fact]
    public void Validate_RejectsNoHoldersZeroSharesDuplicatesAndTooManyDecimals()
    {
        Should.Throw<ArgumentException>(() => HolderShares.Validate([]));
        Should.Throw<ArgumentException>(() => HolderShares.Validate([(A, 1m), (B, 0m)]));
        Should.Throw<ArgumentException>(() => HolderShares.Validate([(A, 0.5m), (A, 0.5m)]));
        Should.Throw<ArgumentException>(() => HolderShares.Validate([(A, 0.33333m), (B, 0.66667m)]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    public void EqualSplit_AlwaysSumsToExactlyOne_AndPassesValidation(int count)
    {
        var shares = HolderShares.EqualSplit(Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7()).ToList());

        shares.Sum(s => s.Share).ShouldBe(1m);
        Should.NotThrow(() => HolderShares.Validate(shares.ToList()));
    }

    [Fact]
    public void EqualSplit_GivesTheRemainderToTheFirstHolder()
    {
        var shares = HolderShares.EqualSplit([A, B, C]);

        shares.Select(s => s.Share).ShouldBe([0.3334m, 0.3333m, 0.3333m]);
    }
}
