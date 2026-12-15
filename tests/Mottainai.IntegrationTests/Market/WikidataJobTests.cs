using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

public class WikidataJobTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Sunday = new(2026, 12, 13, 4, 0, 0, TimeSpan.Zero);

    private static async Task<Guid> AddStockAsync(MarketHarness harness, string key, HomeRegion region, ClassificationOrigin? classified = null, string sector = "technology")
    {
        var id = await harness.AddInstrumentAsync(key, null, null, isin: key);
        await using var db = harness.NewContext();
        (await db.MarketInstruments.SingleAsync(i => i.Id == id, TestContext.Current.CancellationToken)).Region = region;
        if (classified is { } origin)
        {
            db.InstrumentClassifications.Add(new InstrumentClassification { InstrumentId = id, SectorKey = sector, Origin = origin, ClassifiedAt = Sunday });
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return id;
    }

    private static string AnyQid(string sector, string? industry) => AnyQids(sector, industry, 1)[0];

    private static List<string> AnyQids(string sector, string? industry, int count)
    {
        var map = WikidataIndustryMap.Current;
        var entries = typeof(WikidataIndustryMap).GetField("_entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(map) as System.Collections.IDictionary;
        var found = new List<string>();
        foreach (System.Collections.DictionaryEntry entry in entries!)
        {
            var mapped = map.Map((string)entry.Key);
            if (mapped is { } m && m.Sector == sector && m.Industry == industry)
            {
                found.Add((string)entry.Key);
            }
        }

        return found.Count >= count ? [.. found.Order(StringComparer.Ordinal).Take(count)] : throw new InvalidOperationException($"Fewer than {count} Wikidata items map to {sector}/{industry}.");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EuropeanStocks_AreClassifiedByVote_ButNothingBetterRankedIsAskedAboutOrReplaced()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Sunday);
        var alone = await AddStockAsync(harness, "ES0000000001", HomeRegion.Europe);
        var agreed = await AddStockAsync(harness, "ES0000000002", HomeRegion.Europe);
        var yahoo = await AddStockAsync(harness, "ES0000000003", HomeRegion.Europe, ClassificationOrigin.Yahoo, "energy");
        var us = await AddStockAsync(harness, "US0000000004", HomeRegion.US);
        var utility = AnyQid("utilities", "electric_utilities");
        var pharma = AnyQid("health", "pharmaceuticals");
        var biotech = AnyQids("health", "biotechnology", 2);
        harness.Wikidata.Industries["ES0000000001"] = [utility];
        // Two different items that mean the same industry agree; a third that says another sector is outvoted.
        harness.Wikidata.Industries["ES0000000002"] = [biotech[0], biotech[1], AnyQid("materials", "chemicals")];
        harness.Wikidata.Industries["ES0000000003"] = [pharma];

        await harness.Refresh.QueueAsync(MarketRunKind.Wikidata, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        var rows = await read.InstrumentClassifications.ToDictionaryAsync(c => c.InstrumentId, TestContext.Current.CancellationToken);
        (rows[alone].SectorKey, rows[alone].IndustryKey, rows[alone].Origin).ShouldBe(("utilities", null, ClassificationOrigin.Wikidata));
        (rows[agreed].SectorKey, rows[agreed].IndustryKey).ShouldBe(("health", "biotechnology"));
        (rows[yahoo].SectorKey, rows[yahoo].Origin).ShouldBe(("energy", ClassificationOrigin.Yahoo));
        rows.ContainsKey(us).ShouldBeFalse();
        harness.Wikidata.Asked.Order().ShouldBe(["ES0000000001", "ES0000000002"]);
        (await read.MarketRefreshRuns.SingleAsync(r => r.Kind == MarketRunKind.Wikidata, TestContext.Current.CancellationToken)).Status.ShouldBe(MarketRunStatus.Succeeded);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARefusingWikidata_FailsTheRunWithItsCode()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Sunday);
        await AddStockAsync(harness, "ES0000000001", HomeRegion.Europe);
        harness.Wikidata.FailWith = "rate-limited";

        await harness.Refresh.QueueAsync(MarketRunKind.Wikidata, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(r => r.Kind == MarketRunKind.Wikidata, TestContext.Current.CancellationToken);
        (run.Status, run.ErrorCode).ShouldBe((MarketRunStatus.Failed, "rate-limited"));
    }
}
