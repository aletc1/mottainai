using System.Text.RegularExpressions;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Catalogue;

namespace Mottainai.UnitTests.Infrastructure.Market;

public partial class MarketSeedTests
{
    private static readonly MarketSeed Seed = MarketSeed.Load();

    [GeneratedRegex("^[A-Z]{2}[A-Z0-9]{9}[0-9]$")]
    private static partial Regex IsinShape();

    [Fact]
    public void TheSeed_IsEmbedded_WithUniqueKeysAndValidClasses()
    {
        Seed.Instruments.Select(i => i.Key).ShouldBeUnique();
        foreach (var item in Seed.Instruments)
        {
            Enum.TryParse<AssetClass>(item.Class, true, out _).ShouldBeTrue(item.Key);
        }

        Seed.Instruments.ShouldAllBe(i => Regex.IsMatch(i.Key, "^[a-z][a-z0-9-]{1,40}$"));
    }

    [Fact]
    public void EveryPricedSeedInstrument_HasAYahooSymbol_AndTheCashAccountHasNone()
    {
        foreach (var item in Seed.Instruments)
        {
            var assetClass = Enum.Parse<AssetClass>(item.Class, true);
            if (AssetPageBlocks.HasPrice(assetClass))
            {
                item.Symbol.ShouldNotBeNullOrWhiteSpace(item.Key);
            }
            else
            {
                item.Symbol.ShouldBeNull(item.Key);
            }
        }
    }

    [Fact]
    public void TheNames_AreIsins_EachWithANameOrAliases_Within_Limits()
    {
        var names = Seed.Names ?? [];
        names.Select(n => n.Key).ShouldBeUnique();
        foreach (var item in names)
        {
            IsinShape().IsMatch(item.Key).ShouldBeTrue(item.Key);
            (item.Name is not null || item.Aliases is { Length: > 0 }).ShouldBeTrue(item.Key);
            (item.Aliases ?? []).Length.ShouldBeLessThanOrEqualTo(10, item.Key);
            (item.Aliases ?? []).ShouldAllBe(a => !string.IsNullOrWhiteSpace(a) && a.Length <= 100, item.Key);
        }
    }

    [Fact]
    public void TheOrder_HasUniqueKeys_EachASeedKeyOrAnIsin_AndEverySeedInstrumentIsRanked()
    {
        Seed.Order.Select(o => o.Key).ShouldBeUnique();
        var seedKeys = Seed.Instruments.Select(i => i.Key).ToHashSet();
        Seed.Order.ShouldAllBe(o => seedKeys.Contains(o.Key) || IsinShape().IsMatch(o.Key));
        seedKeys.ShouldBeSubsetOf(Seed.Order.Select(o => o.Key));
    }
}
