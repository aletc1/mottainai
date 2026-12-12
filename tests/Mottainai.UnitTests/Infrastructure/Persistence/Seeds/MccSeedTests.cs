using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Infrastructure.Persistence.Seeds;

namespace Mottainai.UnitTests.Infrastructure.Persistence.Seeds;

public class MccSeedTests
{
    [Fact]
    public void EveryRange_IsValid_AndPointsAtACategoryOfTheTemplate()
    {
        var ranges = MccSeeder.Load();
        var keys = CategoryTemplate.Keys.ToHashSet();

        ranges.Count.ShouldBeGreaterThan(100);
        ranges.ShouldAllBe(r => r.MccFrom <= r.MccTo && r.MccFrom >= 1000 && r.MccTo <= 9999);
        ranges.ShouldAllBe(r => keys.Contains(r.CategoryKey));
    }

    [Fact]
    public void Ranges_HaveNoDuplicateKeys()
    {
        var ranges = MccSeeder.Load();

        ranges.Select(r => (r.MccFrom, r.MccTo)).Distinct().Count().ShouldBe(ranges.Count);
    }

    [Theory]
    [InlineData(5411, "groceries.supermarket")]
    [InlineData(5541, "transport.fuel")]
    [InlineData(5812, "restaurants.dining")]
    [InlineData(4900, "utilities")]
    [InlineData(9311, "taxes.other_taxes")]
    public void CommonConsumerCodes_AreMapped(int mcc, string key)
    {
        Resolve(mcc).ShouldBe(key);
    }

    [Fact]
    public void WhenRangesOverlap_TheNarrowestWins()
    {
        Resolve(5541).ShouldBe("transport.fuel"); // single code inside 5511-5599 (transport) inside 5000-5999 (shopping)
        Resolve(5521).ShouldBe("transport"); // only the transport range is narrower than the shopping fallback
        Resolve(5999).ShouldBe("shopping");
    }

    private static string Resolve(int mcc) =>
        MccSeeder.Load().Where(r => r.MccFrom <= mcc && mcc <= r.MccTo).OrderBy(r => r.MccTo - r.MccFrom).First().CategoryKey;
}
