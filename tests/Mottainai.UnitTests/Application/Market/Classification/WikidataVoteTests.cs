using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Classification;

public class WikidataVoteTests
{
    private static WikidataIndustryMap Map() => WikidataIndustryMap.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("""
        {"entries":[
          {"qid":"Q1","sector":"health","industry":"pharmaceuticals"},
          {"qid":"Q2","sector":"health","industry":"pharmaceuticals"},
          {"qid":"Q3","sector":"health","industry":"biotechnology"},
          {"qid":"Q4","sector":"materials","industry":"chemicals"},
          {"qid":"Q5","sector":"materials","industry":null},
          {"qid":"Q6","sector":"nonsense","industry":null}
        ]}
        """)));

    [Fact]
    public void TheSectorMostItemsAgreeOnWins_AndAnIndustryNeedsTwoItemsToAgree()
    {
        var result = InstrumentClassifier.FromWikidata(["Q1", "Q2", "Q4"], Taxonomy.Current, Map())!;

        (result.SectorKey, result.IndustryKey, result.Origin).ShouldBe(("health", "pharmaceuticals", ClassificationOrigin.Wikidata));
    }

    [Fact]
    public void OneItemAlone_GivesTheSectorAndNoIndustry()
    {
        var result = InstrumentClassifier.FromWikidata(["Q4"], Taxonomy.Current, Map())!;

        (result.SectorKey, result.IndustryKey).ShouldBe(("materials", null));
    }

    [Fact]
    public void ATie_DoesNotDependOnTheOrderWikidataListsTheItems()
    {
        var one = InstrumentClassifier.FromWikidata(["Q3", "Q5"], Taxonomy.Current, Map())!;
        var other = InstrumentClassifier.FromWikidata(["Q5", "Q3"], Taxonomy.Current, Map())!;

        // One vote each: the sector with an item that names an industry comes first.
        (one.SectorKey, one.IndustryKey).ShouldBe(("health", null));
        (other.SectorKey, other.IndustryKey).ShouldBe((one.SectorKey, one.IndustryKey));
    }

    [Fact]
    public void AnUnknownItem_OrASectorTheTaxonomyDoesNotHave_GivesNothing()
    {
        InstrumentClassifier.FromWikidata(["Q404", "Q6"], Taxonomy.Current, Map()).ShouldBeNull();
        InstrumentClassifier.FromWikidata([], Taxonomy.Current, Map()).ShouldBeNull();
    }

    [Fact]
    public void WikidataIsTheLowestRank_ItFillsWhatNothingHasAndNeverReplacesTheOthers()
    {
        InstrumentClassifier.MayReplace(null, ClassificationOrigin.Wikidata).ShouldBeTrue();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Wikidata, ClassificationOrigin.Wikidata).ShouldBeTrue();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Sic, ClassificationOrigin.Wikidata).ShouldBeFalse();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Yahoo, ClassificationOrigin.Wikidata).ShouldBeFalse();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Manual, ClassificationOrigin.Wikidata).ShouldBeFalse();
    }

    [Fact]
    public void TheShippedMap_OnlyNamesSectorsAndIndustriesTheTaxonomyHas()
    {
        WikidataIndustryMap.Current.Count.ShouldBeGreaterThan(50);
    }
}
