using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Sources.Sec;

namespace Mottainai.UnitTests.Infrastructure.Market.Sec;

public class SecReadersTests
{
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    [Fact]
    public void TheCompanyFactsReader_KeepsOnlyTheMappedConcepts_AndTheFixtureYieldsItsRestatementAndItsFiftyTwoWeekYear()
    {
        var facts = SecCompanyFactsReader.Read(SecFixtures.Bytes("companyfacts-traps.json"), ConceptMap.UsGaap);

        facts.HasUsGaap.ShouldBeTrue();
        facts.HasIfrs.ShouldBeFalse();
        facts.ByConcept.Keys.ShouldAllBe(k => ConceptMap.UsGaap.ConceptSet.Contains(k));
        facts.ByConcept["us-gaap:Revenues"].Count.ShouldBe(10);

        var accounts = OfficialYearsBuilder.Build(facts, ConceptMap.UsGaap, new FxTable([]));

        // FY2021 was stated, then restated by the next year's 10-K: both versions, the first one as it was public.
        var fy2021 = accounts.Versions.Where(v => v.FiscalYear == 2021).ToList();
        fy2021.Select(v => v.Figures[FundamentalFigures.Revenue]).ShouldBe([1_180_000_000m, 1_165_000_000m]);
        fy2021.Select(v => v.FiledOn).ShouldBe([D(2021, 11, 15), D(2022, 11, 14)]);
        // The year that ended on 2022-10-01 (52 weeks) is FY2022. Its revenue is stated unchanged in two filings, but the next 10-K restates its total assets: two versions, the revenue the same in both.
        // The quarters and the three-month fact are not years.
        var fy2022 = accounts.Versions.Where(v => v.FiscalYear == 2022).ToList();
        fy2022.Select(v => v.Figures[FundamentalFigures.TotalAssets]).ShouldBe([2_250_000_000m, 2_235_000_000m]);
        fy2022.ShouldAllBe(v => v.PeriodEnd == D(2022, 10, 1) && v.Figures[FundamentalFigures.Revenue] == 1_270_000_000m);
        accounts.Current.Select(v => v.FiscalYear).ShouldBe([2019, 2020, 2021, 2022, 2023]);
        accounts.Current[^1].Figures[FundamentalFigures.Revenue].ShouldBe(1_350_000_000m);
        // The operating income of 2023 is stated in euros and the year in dollars, with no rate to convert: missing, not guessed.
        accounts.Current[^1].Figures.ShouldNotContainKey(FundamentalFigures.OperatingIncome);
    }

    [Fact]
    public void AnOtherUnitFact_IsKeptWithItsUnit_AndTheFixtureFiguresReadAsPlainDecimals()
    {
        var facts = SecCompanyFactsReader.Read(SecFixtures.Bytes("companyfacts-plain.json"), ConceptMap.UsGaap);

        facts.ByConcept.Count.ShouldBeGreaterThan(8);
        facts.ByConcept.Values.SelectMany(f => f).ShouldAllBe(f => f.Accession.Length > 0 && f.Form.Length > 0 && f.Unit.Length > 0);
        OfficialYearsBuilder.Build(facts, ConceptMap.UsGaap, new FxTable([])).Current.Count.ShouldBe(5);
    }

    [Fact]
    public void ADocumentThatIsNotJson_IsASchemaChange_NeverAnException()
    {
        var ex = Should.Throw<MarketSourceException>(() => SecCompanyFactsReader.Read("<html>blocked</html>"u8, ConceptMap.UsGaap));

        ex.Code.ShouldBe("schema-changed");
    }

    [Fact]
    public void TheSubmissionsReader_ReadsTheParallelArrays_AndTheTickersFileItsTable()
    {
        const string submission = """
            {"cik":"1999005","name":"Synthetic Corp","sic":"3571","entityType":"operating","tickers":["SYN","SYN-P"],"exchanges":["Nasdaq"],
             "filings":{"recent":{"accessionNumber":["0001999005-26-000010","0001999005-26-000011"],"filingDate":["2026-02-20","2026-05-04"],"reportDate":["2025-12-31",""],
             "form":["10-K","10-Q"],"primaryDocument":["syn-10k.htm","syn-10q.htm"]}}}
            """;
        var read = SecSubmissionsReader.Read(Encoding.UTF8.GetBytes(submission));

        read.Cik.ShouldBe("0001999005");
        (read.Sic, read.EntityType).ShouldBe(("3571", "operating"));
        read.Tickers.ShouldBe(["SYN", "SYN-P"]);
        read.Filings.Select(f => (f.Form, f.FiledOn, f.PrimaryDocument)).ShouldBe([("10-K", D(2026, 2, 20), "syn-10k.htm"), ("10-Q", D(2026, 5, 4), "syn-10q.htm")]);
        read.Filings[0].ReportDate.ShouldBe(D(2025, 12, 31));
        read.Filings[1].ReportDate.ShouldBeNull();

        const string tickers = """{"fields":["cik","name","ticker","exchange"],"data":[[1999005,"Synthetic Corp","SYN","Nasdaq"],[1999006,"Other","OTH",null],["x","Bad","BAD","NYSE"]]}""";
        SecSubmissionsReader.ReadTickers(Encoding.UTF8.GetBytes(tickers)).ShouldBe([new SecTicker("0001999005", "Synthetic Corp", "SYN", "Nasdaq"), new SecTicker("0001999006", "Other", "OTH", null)]);
        Should.Throw<MarketSourceException>(() => SecSubmissionsReader.ReadTickers("{}"u8.ToArray())).Code.ShouldBe("schema-changed");
    }

    [Fact]
    public async Task TheDailyIndex_IsReadByColumns_SkippingTheHeaderAndLinesThatAreNotRows()
    {
        var header = "Form Type   Company Name".PadRight(74) + "CIK".PadRight(12) + "Date Filed".PadRight(12) + "File Name";
        static string Row(string form, string name, string cik, string date) => form.PadRight(12) + name.PadRight(62) + cik.PadRight(12) + date.PadRight(12) + "edgar/data/x.txt";
        var text = string.Join('\n', "Description: Daily Index", header, new string('-', 120), Row("10-K", "Synthetic Corp", "1999005", "20261221"), Row("10-Q", "Other Corp", "1999006", "20261221"), "short line", Row("10-K", "Bad", "ABC", "20261221"));

        var entries = await SecDailyIndexParser.ParseAsync(new StringReader(text), TestContext.Current.CancellationToken);

        entries.ShouldBe([new SecIndexEntry("10-K", "0001999005", D(2026, 12, 21)), new SecIndexEntry("10-Q", "0001999006", D(2026, 12, 21))]);
    }

    [Fact]
    public async Task TheRangeStream_ReadsABigFileInBlocks_SeeksBack_AndAZipIsReadEntryByEntryFromIt()
    {
        var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var cik in new[] { "0000000001", "0000000002", "0000000003" })
            {
                await using var entry = archive.CreateEntry($"CIK{cik}.json", CompressionLevel.SmallestSize).Open();
                await entry.WriteAsync(SecFixtures.Bytes("companyfacts-plain.json"), TestContext.Current.CancellationToken);
            }
        }

        var server = new RangeServer(zip.ToArray());
        using var http = new HttpClient(server);
        await using var stream = await HttpRangeStream.OpenAsync(http, new Uri("https://example.invalid/facts.zip"), "sec", 64 * 1024, TestContext.Current.CancellationToken);

        stream.Length.ShouldBe(zip.Length);
        stream.CanSeek.ShouldBeTrue();
        using var read = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, TestContext.Current.CancellationToken);
        read.Entries.Select(e => e.Name).ShouldBe(["CIK0000000001.json", "CIK0000000002.json", "CIK0000000003.json"]);
        await using var second = await read.Entries[1].OpenAsync(TestContext.Current.CancellationToken);
        var buffer = new byte[read.Entries[1].Length];
        await second.ReadExactlyAsync(buffer, TestContext.Current.CancellationToken);
        buffer.ShouldBe(SecFixtures.Bytes("companyfacts-plain.json"));
        // A handful of block requests, not one per read.
        server.Requests.ShouldBeLessThan(12);
    }

    [Fact]
    public async Task AServerThatIgnoresRanges_IsReportedSoTheCallerCanFallBack()
    {
        using var http = new HttpClient(new RangeServer([1, 2, 3], honourRanges: false));

        var ex = await Should.ThrowAsync<MarketSourceException>(() => HttpRangeStream.OpenAsync(http, new Uri("https://example.invalid/f.zip"), "sec", 64 * 1024, TestContext.Current.CancellationToken));

        ex.Code.ShouldBe("range-not-supported");
    }

    [Fact]
    public async Task TheBulkRead_VisitsOnlyTheCompaniesWanted_AndStopsWhenTheHandlerSays()
    {
        var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in new[] { "CIK0000000001.json", "CIK0000000002.json", "CIK0000000003.json", "notes.txt" })
            {
                await using var entry = archive.CreateEntry(name).Open();
                await entry.WriteAsync(SecFixtures.Bytes("companyfacts-plain.json"), TestContext.Current.CancellationToken);
            }
        }

        using var http = new HttpClient(new RangeServer(zip.ToArray()));
        var source = new SecFilingsSource(http, Options.Create(new MarketOptions { Sec = new SecOptions { UserAgent = "Synthetic/1.0 (nobody@example.invalid)", BulkBlockBytes = 64 * 1024 } }));
        var seen = new List<string>();

        var completed = await source.ReadBulkCompanyFactsAsync(ConceptMap.UsGaap, cik => cik != "0000000002", (cik, facts) =>
        {
            seen.Add(cik);
            facts.HasUsGaap.ShouldBeTrue();

            return Task.FromResult(seen.Count < 1);
        }, TestContext.Current.CancellationToken);

        completed.ShouldBeFalse();
        seen.ShouldBe(["0000000001"]);
        seen.Clear();
        (await source.ReadBulkCompanyFactsAsync(ConceptMap.UsGaap, cik => cik != "0000000002", (cik, _) => { seen.Add(cik); return Task.FromResult(true); }, TestContext.Current.CancellationToken)).ShouldBeTrue();
        seen.ShouldBe(["0000000001", "0000000003"]);
    }

    [Fact]
    public async Task WithoutTheContact_NoRequestIsMade_AndAFilingNameThatIsNotOneIsNeverAskedFor()
    {
        var server = new RangeServer([]);
        using var http = new HttpClient(server);
        var unconfigured = new SecFilingsSource(http, Options.Create(new MarketOptions()));
        unconfigured.IsConfigured.ShouldBeFalse();
        (await Should.ThrowAsync<MarketSourceException>(() => unconfigured.GetTickersAsync(TestContext.Current.CancellationToken))).Code.ShouldBe("not-configured");
        server.Requests.ShouldBe(0);

        var configured = new SecFilingsSource(http, Options.Create(new MarketOptions { Sec = new SecOptions { UserAgent = "Synthetic/1.0 (nobody@example.invalid)" } }));
        (await configured.GetFilingDocumentAsync("0001999005", "../../etc", "x.htm", TestContext.Current.CancellationToken)).ShouldBeNull();
        (await configured.GetFilingDocumentAsync("0001999005", "0001999005-26-000010", "../x.htm", TestContext.Current.CancellationToken)).ShouldBeNull();
        server.Requests.ShouldBe(0);
        (await Should.ThrowAsync<MarketSourceException>(() => configured.GetSubmissionAsync("12345", TestContext.Current.CancellationToken))).Code.ShouldBe("invalid-cik");
    }

    [Theory]
    [InlineData("Synthetic/1.0 (nobody@example.invalid)", true)]
    [InlineData("Synthetic/1.0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TheContactMustCarryAMailbox(string? agent, bool configured) => new SecOptions { UserAgent = agent }.IsConfigured.ShouldBe(configured);
}
