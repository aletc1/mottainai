using System.Text;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Infrastructure.Market.Sources.XbrlOrg;

namespace Mottainai.UnitTests.Infrastructure.Market.Esef;

/// <summary>The xBRL-JSON reader and the index reader on invented payloads shaped like the register's (INV-5 part B). Nothing here is a real report.</summary>
public class EsefReaderTests
{
    private static readonly EsefReportRef Ref = new("9001", new DateOnly(2026, 4, 30), "published");

    private static string Fact(string id, string concept, string period, string? unit, string value, string extra = "") =>
        $$"""
        "{{id}}": { "value": {{value}}, "decimals": -3, "dimensions": { "concept": "{{concept}}", "entity": "scheme:AAAAAAAAAAAAAAAAAA01", "period": "{{period}}"{{(unit is null ? "" : $", \"unit\": \"{unit}\"")}}{{extra}} } }
        """;

    private static byte[] Report(params string[] facts) => Encoding.UTF8.GetBytes("{ \"documentInfo\": { \"documentType\": \"https://xbrl.org/2021/xbrl-json\" }, \"facts\": {" + string.Join(",", facts) + "} }");

    [Fact]
    public void FlowsAndInstants_AreReadWithTheirPeriodsTheDayBeforeTheExclusiveEnd_AndTheirUnitsNormalised()
    {
        var json = Report(
            Fact("f1", "ifrs-full:Revenue", "2025-01-01T00:00:00/2026-01-01T00:00:00", "iso4217:EUR", "\"1200.5\""),
            Fact("f2", "ifrs-full:Assets", "2026-01-01T00:00:00", "iso4217:EUR", "\"5000\""),
            Fact("f3", "ifrs-full:DilutedEarningsLossPerShare", "2025-01-01T00:00:00/2026-01-01T00:00:00", "iso4217:EUR/xbrli:shares", "2.4"),
            Fact("f4", "ifrs-full:AdjustedWeightedAverageShares", "2025-01-01T00:00:00/2026-01-01T00:00:00", "xbrli:shares", "\"50000000\""));

        var read = EsefReportReader.Read(json, ConceptMap.Ifrs, Ref, withNotes: false);

        read.FactCount.ShouldBe(4);
        var revenue = read.Facts.ByConcept["ifrs-full:Revenue"].Single();
        (revenue.Start, revenue.End, revenue.Value, revenue.Unit, revenue.Form, revenue.Accession, revenue.Filed, revenue.DateBasis)
            .ShouldBe((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), 1200.5m, "EUR", "ESEF", "esef:9001", new DateOnly(2026, 4, 30), "published"));
        var assets = read.Facts.ByConcept["ifrs-full:Assets"].Single();
        (assets.Start, assets.End).ShouldBe((null, new DateOnly(2025, 12, 31)));
        read.Facts.ByConcept["ifrs-full:DilutedEarningsLossPerShare"].Single().Unit.ShouldBe("EUR/shares");
        read.Facts.ByConcept["ifrs-full:AdjustedWeightedAverageShares"].Single().Unit.ShouldBe("shares");
        read.Facts.HasIfrs.ShouldBeTrue();
    }

    [Fact]
    public void ADimensionalFact_AConceptNobodyAsked_AndANilValue_AreNotKept()
    {
        var json = Report(
            Fact("f1", "ifrs-full:Revenue", "2025-01-01T00:00:00/2026-01-01T00:00:00", "iso4217:EUR", "\"1000\"", ", \"ifrs-full:SegmentsAxis\": \"ifrs-full:AllSegmentsMember\""),
            Fact("f2", "ifrs-full:SomethingElse", "2025-01-01T00:00:00/2026-01-01T00:00:00", "iso4217:EUR", "\"7\""),
            Fact("f3", "ifrs-full:GrossProfit", "2025-01-01T00:00:00/2026-01-01T00:00:00", "iso4217:EUR", "null"),
            Fact("f4", "ifrs-full:Equity", "2026-01-01T00:00:00", "iso4217:EUR", "\"900\""));

        var read = EsefReportReader.Read(json, ConceptMap.Ifrs, Ref, withNotes: false);

        read.Facts.ByConcept.Keys.ShouldBe(["ifrs-full:Equity"]);
    }

    [Fact]
    public void AnIssuersOwnConcept_IsKeptOnlyWhenTheMapNamesIt()
    {
        var json = Report(Fact("f1", "acme:OperatingResult", "2025-01-01T00:00:00/2026-01-01T00:00:00", "iso4217:EUR", "\"190\""));

        EsefReportReader.Read(json, ConceptMap.Ifrs, Ref, false).Facts.ByConcept.ShouldBeEmpty();
        EsefReportReader.Read(json, ConceptMap.Ifrs.WithExtensions([("operatingIncome", "acme:OperatingResult")]), Ref, false).Facts.ByConcept.Keys.ShouldBe(["acme:OperatingResult"]);
    }

    [Fact]
    public void ANote_IsKeptUnderTheApplicationsKey_OnlyForTheLatestPeriod_AndOnlyWhenAsked()
    {
        // The value comes before the dimensions here, as the register writes it: the reader finds out what it was after it has passed it.
        var json = Report(
            Fact("n1", "ifrs-full:DisclosureOfFinancialRiskManagementExplanatory", "2024-01-01T00:00:00/2025-01-01T00:00:00", null, "\"<p>old risk</p>\"", ", \"language\": \"es\""),
            Fact("n2", "ifrs-full:DisclosureOfFinancialRiskManagementExplanatory", "2025-01-01T00:00:00/2026-01-01T00:00:00", null, "\"<p>current risk</p>\"", ", \"language\": \"es\""),
            Fact("n3", "ifrs-full:DisclosureOfTradeAndOtherPayablesExplanatory", "2025-01-01T00:00:00/2026-01-01T00:00:00", null, "\"<p>not stored</p>\""),
            Fact("n4", "ifrs-full:DisclosureOfEntitysReportableSegmentsExplanatory", "2025-01-01T00:00:00/2026-01-01T00:00:00", null, "\"<p>seg</p>\"", ", \"ifrs-full:ConsolidatedAxis\": \"x\""));

        var with = EsefReportReader.Read(json, ConceptMap.Ifrs, Ref, withNotes: true);
        var without = EsefReportReader.Read(json, ConceptMap.Ifrs, Ref, withNotes: false);

        with.Notes.Select(n => (n.Key, n.Html, n.PeriodEnd)).ShouldBe([("risk-management", "<p>current risk</p>", new DateOnly(2025, 12, 31))]);
        with.Language.ShouldBe("es");
        without.Notes.ShouldBeEmpty();
    }

    [Fact]
    public void AReportThatIsNotXbrlJson_FailsWithASchemaCode_NotAnExceptionMessage()
    {
        var ex = Should.Throw<MarketSourceException>(() => EsefReportReader.Read("<html>not json</html>"u8, ConceptMap.Ifrs, Ref, false));

        ex.Code.ShouldBe("schema-changed");
        ex.Message.ShouldNotContain("html");
    }

    [Fact]
    public void TheIndexPage_KeepsOnlyReportsOfAnEntityWithALei_AndReadsTheirDates()
    {
        const string page = """
            { "data": [
              { "type": "filing", "id": "11", "attributes": { "period_end": "2025-12-31", "country": "es", "date_added": "2026-04-02 10:11:12.123456", "published": "2026-03-30 00:00:00", "json_url": "/L/2025-12-31/ESEF/ES/0/a.json", "report_url": "/L/2025-12-31/ESEF/ES/0/a.html" },
                "relationships": { "entity": { "data": { "type": "entity", "id": "e1" } } } },
              { "type": "filing", "id": "12", "attributes": { "period_end": "2025-12-31", "country": "UA", "date_added": "2026-04-03 00:00:00", "published": null, "json_url": "/N/x.json" },
                "relationships": { "entity": { "data": { "type": "entity", "id": "e2" } } } },
              { "type": "filing", "id": "13", "attributes": { "period_end": "bad", "date_added": "2026-04-03 00:00:00" },
                "relationships": { "entity": { "data": { "type": "entity", "id": "e1" } } } }
            ],
            "included": [
              { "type": "entity", "id": "e1", "attributes": { "identifier": "aaaaaaaaaaaaaaaaaa01", "name": "Acme SA" } },
              { "type": "entity", "id": "e2", "attributes": { "identifier": "EDRPOU-38272117", "name": "No LEI" } }
            ],
            "meta": { "count": 27839 } }
            """;

        var result = EsefIndexReader.Read(Encoding.UTF8.GetBytes(page));

        result.Total.ShouldBe(27839);
        var entry = result.Entries.Single();
        (entry.ReportId, entry.Lei, entry.Name, entry.Country, entry.PeriodEnd).ShouldBe(("11", "AAAAAAAAAAAAAAAAAA01", "Acme SA", "ES", new DateOnly(2025, 12, 31)));
        (entry.AddedAt, entry.PublishedAt).ShouldBe((new DateTimeOffset(2026, 4, 2, 10, 11, 12, TimeSpan.Zero).AddTicks(1_234_560), new DateTimeOffset(2026, 3, 30, 0, 0, 0, TimeSpan.Zero)));
        entry.JsonUrl.ShouldBe("/L/2025-12-31/ESEF/ES/0/a.json");
    }
}
