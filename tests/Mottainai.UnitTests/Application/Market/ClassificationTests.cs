using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market;

public class ClassificationTests
{
    private static readonly Taxonomy Taxonomy = Taxonomy.Current;
    private static readonly YahooIndustryMap Map = YahooIndustryMap.Current;

    [Fact]
    public void TheTaxonomy_HasElevenSectorsAndSixtyThreeIndustries_EachInASectorThatExists()
    {
        Taxonomy.Sectors.Count.ShouldBe(11);
        Taxonomy.Industries.Count.ShouldBe(63);
        Taxonomy.Industries.ShouldAllBe(i => Taxonomy.IsSector(i.Sector));
        Taxonomy.Industries.ShouldAllBe(i => i.Es.Length > 0 && i.En.Length > 0);
    }

    [Fact]
    public void EveryKeyOfTheYahooMap_IsInTheTaxonomy_AndEverySectorHasAFallback()
    {
        Map.IndustryKeys.ShouldAllBe(k => Taxonomy.IsIndustry(k));
        Map.SectorKeys.ShouldAllBe(k => Taxonomy.IsSector(k));
        Map.SectorKeys.Distinct().Count().ShouldBe(Taxonomy.Sectors.Count);
    }

    [Theory]
    [InlineData("Technology", "Software - Application", "technology", "software")]
    [InlineData("Healthcare", "Drug Manufacturers - General", "health", "pharmaceuticals")]
    [InlineData("Communication Services", "Internet Content & Information", "communication", "interactive_media")]
    [InlineData("Financial Services", "Credit Services", "financials", "consumer_finance")]
    [InlineData("Consumer Cyclical", "Internet Retail", "consumer_discretionary", "retail_internet")]
    [InlineData("Utilities", "Utilities - Regulated Electric", "utilities", "electric_utilities")]
    [InlineData("Industrials", "Specialty Industrial Machinery", "industrials", "machinery")]
    public void AYahooIndustry_MapsToItsIndustry_AndItsSectorFollows(string sector, string industry, string expectedSector, string expectedIndustry) =>
        Map.Map(sector, industry, Taxonomy).ShouldBe((expectedSector, expectedIndustry));

    [Fact]
    public void AnIndustryTheMapDoesNotKnow_FallsBackToTheSectorOnly_AndNoLabelsGiveNothing()
    {
        Map.Map("Energy", "Uranium", Taxonomy).ShouldBe(("energy", null));
        Map.Map("Consumer Cyclical", "Personal Services", Taxonomy).ShouldBe(("consumer_discretionary", null));
        Map.Map(" industrials ", " specialty industrial machinery ", Taxonomy).ShouldBe(("industrials", "machinery")); // labels are matched trimmed and case-insensitively
        Map.Map("Nonsense", "Nonsense", Taxonomy).ShouldBeNull();
        Map.Map(null, null, Taxonomy).ShouldBeNull();
    }

    [Fact]
    public void TheFunnelExclusions_AreBanksInsurersOtherFinancialsAndReits_AndASpacIsAnOtherFinancial()
    {
        Taxonomy.IsExcludedFromFunnel("financials", "banks").ShouldBeTrue();
        Taxonomy.IsExcludedFromFunnel("financials", "insurance").ShouldBeTrue();
        Taxonomy.IsExcludedFromFunnel("real_estate", "reits").ShouldBeTrue();
        Taxonomy.IsExcludedFromFunnel("technology", "software").ShouldBeFalse();
        Taxonomy.IsExcludedFromFunnel("real_estate", "real_estate_management").ShouldBeFalse();
        // The sector alone: every financial industry is excluded, so is the sector; a real-estate sector cannot be told from a developer.
        Taxonomy.IsExcludedFromFunnel("financials", null).ShouldBeTrue();
        Taxonomy.IsExcludedFromFunnel("real_estate", null).ShouldBeFalse();
        var shell = InstrumentClassifier.FromYahoo("Financial Services", "Shell Companies", Taxonomy, Map)!;
        Taxonomy.IsExcludedFromFunnel(shell.SectorKey, shell.IndustryKey).ShouldBeTrue();
    }

    [Fact]
    public void FromYahoo_KeepsTheSourcesOwnLabelsAndSaysItCameFromYahoo()
    {
        var result = InstrumentClassifier.FromYahoo("Technology", "Semiconductors", Taxonomy, Map)!;

        result.Origin.ShouldBe(ClassificationOrigin.Yahoo);
        result.SourceLabel.ShouldBe("Technology / Semiconductors");
        InstrumentClassifier.FromYahoo("Nonsense", null, Taxonomy, Map).ShouldBeNull();
    }

    [Theory]
    [InlineData(null, ClassificationOrigin.Yahoo, true)]
    [InlineData(ClassificationOrigin.Yahoo, ClassificationOrigin.Yahoo, true)] // a source refreshes its own row
    [InlineData(ClassificationOrigin.Sic, ClassificationOrigin.Yahoo, true)] // a better source replaces a worse one
    [InlineData(ClassificationOrigin.Yahoo, ClassificationOrigin.Sic, false)]
    [InlineData(ClassificationOrigin.Yahoo, ClassificationOrigin.Wikidata, false)]
    [InlineData(ClassificationOrigin.Manual, ClassificationOrigin.Yahoo, false)] // a person's correction is never replaced by a pass
    [InlineData(ClassificationOrigin.Manual, ClassificationOrigin.Manual, false)]
    public void AnAutomaticResult_NeverReplacesAPersonsCorrection_OrABetterSource(ClassificationOrigin? stored, ClassificationOrigin incoming, bool replaces) =>
        InstrumentClassifier.MayReplace(stored, incoming).ShouldBe(replaces);
}
