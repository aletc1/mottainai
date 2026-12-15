using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Official;

public class OfficialHelpersTests
{
    [Theory]
    [InlineData("BRK.B", "BRK-B")]
    [InlineData("BRK/B", "BRK-B")]
    [InlineData("brk-b", "BRK-B")]
    [InlineData(" AAPL ", "AAPL")]
    public void ATickerHasOneSpelling(string raw, string expected) => TickerNormaliser.Normalise(raw).ShouldBe(expected);

    [Theory]
    [InlineData("ABC", "3571", null, false, true, SecFilerKind.OperatingCompany)]
    [InlineData("ABC", "3571", null, false, false, SecFilerKind.NoRecentAnnualReport)]
    [InlineData("ABC-P", "3571", null, false, true, SecFilerKind.NonCommonListing)]
    [InlineData("ABC-WT", "3571", null, false, true, SecFilerKind.NonCommonListing)]
    [InlineData("ABC.U", "6770", null, false, true, SecFilerKind.NonCommonListing)]
    [InlineData("ABCU", "6770", null, false, true, SecFilerKind.BlankCheck)]
    [InlineData("ETF", "6221", null, false, true, SecFilerKind.FundOrTrust)]
    [InlineData("TRST", "6798", "investment", false, true, SecFilerKind.FundOrTrust)]
    [InlineData("FND", "6199", null, true, true, SecFilerKind.FundOrTrust)]
    public void TheKindOfAListedTicker_FollowsTheSuffixTheFormsAndTheCode(string ticker, string sic, string? entityType, bool fundForms, bool recentAnnual, SecFilerKind expected) =>
        SecUniverseRules.KindOf(ticker, sic, entityType, fundForms, recentAnnual).ShouldBe(expected);

    [Fact]
    public void TheUniverse_IsUsExchangesAndAnAnnualReportInTheLastEighteenMonths()
    {
        SecUniverseRules.IsUsExchange("Nasdaq").ShouldBeTrue();
        SecUniverseRules.IsUsExchange("OTC").ShouldBeFalse();
        var today = new DateOnly(2026, 12, 14);
        SecUniverseRules.HasRecentAnnualReport(new DateOnly(2025, 6, 30), today).ShouldBeTrue();
        SecUniverseRules.HasRecentAnnualReport(new DateOnly(2025, 6, 1), today).ShouldBeFalse();
        SecUniverseRules.HasRecentAnnualReport(null, today).ShouldBeFalse();
        SecUniverseRules.IsPeriodicForm("10-K/A").ShouldBeTrue();
        SecUniverseRules.IsPeriodicForm("8-K").ShouldBeFalse();
    }

    [Fact]
    public void TheTenKCut_ChoosesTheItemFollowedByTheLongestStretch_NotTheTableOfContents()
    {
        var filler = string.Join('\n', Enumerable.Repeat("Synthetic sentence about the invented company and nothing else at all.", 40));
        var text = $"""
            Table of contents
            Item 1. Business
            Item 1A. Risk Factors
            Item 7. Management's Discussion
            PART I
            Item 1. Business
            {filler}
            Item 1A. Risk Factors
            {filler}
            {filler}
            Item 1B. Unresolved Staff Comments
            None.
            PART II
            Item 7. Management's Discussion and Analysis
            {filler}
            Item 8. Financial Statements
            """;

        var sections = TenKSections.Cut(text);

        sections.Select(s => s.Key).ShouldBe(["item-1", "item-1a", "item-7"]);
        sections.Single(s => s.Key == "item-1a").Text.Length.ShouldBeGreaterThan(sections.Single(s => s.Key == "item-1").Text.Length);
        sections.Single(s => s.Key == "item-1").Text.ShouldStartWith("Item 1. Business");
        sections.ShouldAllBe(s => !s.Text.Contains("Table of contents", StringComparison.Ordinal));
    }

    [Fact]
    public void ASectionThatIsOnlyACrossReference_IsNotASection()
    {
        var text = "Item 1. Business\nSee below.\nItem 1A. Risk Factors\nNot required.\nItem 7. MD&A\nSee Part II.";

        TenKSections.Cut(text).ShouldBeEmpty();
    }

    [Fact]
    public void HtmlToText_DropsTagsScriptsAndTheXbrlHeader_KeepsLinesAndCells_AndDecodesEntities()
    {
        const string html = "<html><head><title>x</title><style>p{color:red}</style></head><body><ix:header><ix:hidden>secret facts</ix:hidden></ix:header>"
            + "<script>var a = 1;</script><!-- a comment --><div>Item&nbsp;1A. Risk&#160;Factors</div><p>First &amp; second.<br/>Third line</p>"
            + "<table><tr><td>Revenue</td><td>1,000</td></tr></table></body></html>";

        var text = HtmlToText.Convert(html);

        text.ShouldBe("Item 1A. Risk Factors\nFirst & second.\nThird line\nRevenue | 1,000 |", StringCompareShould.IgnoreLineEndings);
        text.ShouldNotContain("secret");
        text.ShouldNotContain("color");
        text.ShouldNotContain("var a");
    }

    [Fact]
    public void ATokenEstimate_IsCharactersOverFour_RoundedUp()
    {
        TokenEstimate.Of("").ShouldBe(0);
        TokenEstimate.Of("abcd").ShouldBe(1);
        TokenEstimate.Of("abcde").ShouldBe(2);
    }

    [Fact]
    public void TheSicMap_HoldsOnlyTaxonomyIndustries_TheNarrowestRangeWins_AndAnUnmappedCodeGivesNothing()
    {
        SicMap.Current.IndustryKeys.ShouldAllBe(k => Taxonomy.Current.IsIndustry(k));
        SicMap.Current.IndustryOf("1381").ShouldBe("oil_gas_services");
        SicMap.Current.IndustryOf("1311").ShouldBe("oil_gas_upstream");
        SicMap.Current.IndustryOf("8111").ShouldBe("commercial_services");
        SicMap.Current.IndustryOf("0000").ShouldBeNull();
        SicMap.Current.IndustryOf(null).ShouldBeNull();
        SicMap.Current.IndustryOf("abcd").ShouldBeNull();
    }

    [Fact]
    public void FromSic_GivesTheSectorOfTheIndustry_AndSaysItCameFromSic()
    {
        var result = InstrumentClassifier.FromSic("7372", Taxonomy.Current, SicMap.Current);

        result.ShouldNotBeNull();
        result.Origin.ShouldBe(ClassificationOrigin.Sic);
        result.SourceLabel.ShouldBe("SIC 7372");
        result.SectorKey.ShouldBe(Taxonomy.Current.SectorOf(result.IndustryKey!));
        InstrumentClassifier.FromSic("0000", Taxonomy.Current, SicMap.Current).ShouldBeNull();
    }

    [Fact]
    public void TheOrder_IsManualThenYahooThenSicThenWikidata()
    {
        InstrumentClassifier.MayReplace(null, ClassificationOrigin.Sic).ShouldBeTrue();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Wikidata, ClassificationOrigin.Sic).ShouldBeTrue();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Sic, ClassificationOrigin.Sic).ShouldBeTrue();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Yahoo, ClassificationOrigin.Sic).ShouldBeFalse();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Manual, ClassificationOrigin.Sic).ShouldBeFalse();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Sic, ClassificationOrigin.Yahoo).ShouldBeTrue();
        InstrumentClassifier.MayReplace(ClassificationOrigin.Sic, ClassificationOrigin.Wikidata).ShouldBeFalse();
    }

    [Fact]
    public void PointInTime_TakesTheLatestFilingAtOrBeforeTheOneInQuestion()
    {
        var end = new DateOnly(2021, 12, 31);
        var first = new OfficialFact(end.AddDays(-364), end, 1180m, "USD", "0001-22-000001", "10-K", new DateOnly(2022, 2, 15));
        var restated = first with { Value = 1165m, Accession = "0001-23-000001", Filed = new DateOnly(2023, 2, 14) };

        PointInTime.ValueKnownOn([first, restated], (new DateOnly(2022, 6, 1), "z"))!.Value.ShouldBe(1180m);
        PointInTime.ValueKnownOn([first, restated], (new DateOnly(2023, 2, 14), "0001-23-000001"))!.Value.ShouldBe(1165m);
        PointInTime.ValueKnownOn([first, restated], (new DateOnly(2021, 1, 1), "a")).ShouldBeNull();
    }
}
