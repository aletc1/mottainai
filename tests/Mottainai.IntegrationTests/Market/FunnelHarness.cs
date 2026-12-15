using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>A synthetic universe for the funnel: stocks across regions and sectors, each with a quote, a classification and four years of accounts, all invented.</summary>
internal static class FunnelHarness
{
    public static readonly DateTimeOffset Monday = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    public static readonly string[] Sectors = ["industrials", "technology", "health", "utilities"];

    public static readonly HomeRegion[] SixRegions = [HomeRegion.US, HomeRegion.Europe, HomeRegion.Japan, HomeRegion.AsiaPacific, HomeRegion.Canada, HomeRegion.Other];

    public sealed class Captured
    {
        public MarketOptions Options { get; set; } = new();
    }

    public static Task<MarketHarness> CreateAsync(PostgresFixture postgres, Captured captured, Action<MarketOptions>? configure = null, bool withoutSqlLogs = false) =>
        MarketHarness.CreateAsync(postgres, Monday, configure: o =>
        {
            captured.Options = o;
            configure?.Invoke(o);
        }, withoutSqlLogs: withoutSqlLogs);

    /// <summary>
    /// <paramref name="count"/> companies, the i-th in region i mod regions and sector i mod sectors, with an operating income that differs from company to company so every rank is distinct:
    /// "co-000", "co-001"…
    /// </summary>
    public static Task<List<Guid>> SeedAsync(MarketHarness harness, int count, HomeRegion[] regions, Action<int, List<MarketFundamentalYear>>? shape = null) =>
        SeedAsync(harness.Database, Monday, 2022, count, regions, shape);

    /// <summary>The same universe in any test database: quotes from the day before <paramref name="now"/> and four fiscal years from <paramref name="firstYear"/> on.</summary>
    public static async Task<List<Guid>> SeedAsync(TestDatabase database, DateTimeOffset now, int firstYear, int count, HomeRegion[] regions, Action<int, List<MarketFundamentalYear>>? shape = null)
    {
        await using var db = database.NewContext();
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var instrument = new MarketInstrument
            {
                Key = $"co-{i:000}", Isin = $"XX{i:0000000000}", Name = $"co-{i:000}", AssetClass = AssetClass.Stock, AssetClassOrigin = ClassOrigin.Rule, SearchText = $"co-{i:000}", IsActive = true,
                Region = regions[i % regions.Length], SecurityType = "Common Stock", Country = "ES",
            };
            db.MarketInstruments.Add(instrument);
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = instrument.Id, Provider = "yahoo", Symbol = $"S{i:000}", Origin = SymbolOrigin.Seed });
            db.FundamentalSnapshots.Add(new MarketFundamentalSnapshot
            {
                InstrumentId = instrument.Id, Source = "yahoo-fundamentals", MarketCap = 1_000_000_000m + i * 1_000_000m, MarketCapCurrency = "EUR", MarketCapEur = 1_000_000_000m + i * 1_000_000m,
                MarketCapAt = now.AddDays(-1), Price = 10m, PriceAt = now.AddDays(-1),
            });
            db.InstrumentClassifications.Add(new InstrumentClassification { InstrumentId = instrument.Id, SectorKey = Sectors[i % Sectors.Length], Origin = ClassificationOrigin.Yahoo, ClassifiedAt = now });

            var years = Enumerable.Range(firstYear, 4).Select(fy =>
            {
                var y = new MarketFundamentalYear
                {
                    InstrumentId = instrument.Id, FiscalYear = fy, PeriodEnd = new DateOnly(fy, 12, 31), Currency = "EUR", Source = "yahoo-fundamentals",
                    FetchedAt = now.AddDays(-2), LastConfirmedAt = now.AddDays(-2),
                };
                y.SetFigure(FundamentalFigures.OperatingIncome, 50m + i * 7m % 90m);
                y.SetFigure(FundamentalFigures.TotalAssets, 1000m);
                y.SetFigure(FundamentalFigures.FreeCashFlow, 80m + i % 13);
                y.SetFigure(FundamentalFigures.Ebitda, 150m);
                y.SetFigure(FundamentalFigures.TotalDebt, 100m);
                y.SetFigure(FundamentalFigures.Cash, 50m);
                y.SetFigure(FundamentalFigures.SharesOutstanding, 100m);
                y.SetFigure(FundamentalFigures.NetIncome, 100m);
                y.SetFigure(FundamentalFigures.EpsDiluted, 1m + (fy - firstYear) * 0.1m);

                return y;
            }).ToList();
            shape?.Invoke(i, years);
            db.FundamentalYears.AddRange(years);
            ids.Add(instrument.Id);
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return ids;
    }

    /// <summary>Moves the clock on and gives every stock a quote from the day before, as the nightly job would have.</summary>
    public static async Task AdvanceAsync(MarketHarness harness, int days)
    {
        harness.Clock.Now = harness.Clock.Now.AddDays(days);
        await using var db = harness.NewContext();
        foreach (var snapshot in await db.FundamentalSnapshots.ToListAsync(TestContext.Current.CancellationToken))
        {
            (snapshot.PriceAt, snapshot.MarketCapAt) = (harness.Clock.Now.AddDays(-1), harness.Clock.Now.AddDays(-1));
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<Guid> RunAsync(MarketHarness harness)
    {
        await harness.Refresh.QueueAsync(MarketRunKind.Funnel, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        await using var db = harness.NewContext();

        return (await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstAsync(TestContext.Current.CancellationToken)).Id;
    }
}
