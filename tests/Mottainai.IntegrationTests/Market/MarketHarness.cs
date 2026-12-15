using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Catalogue;
using Mottainai.Web.Infrastructure.Market.Refresh;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Infrastructure.Tenancy;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The real refresh engine and the real database with fake sources, a clock the test moves, and a logger that keeps everything it is given.</summary>
internal sealed class MarketHarness : IAsyncDisposable
{
    private readonly TestDatabase _database;
    private readonly ServiceProvider _services;

    private MarketHarness(TestDatabase database, ServiceProvider services, MutableClock clock, FakeMarketData data, FakeFigi figi, FakeXetra xetra, FakeFrankfurt frankfurt, CapturingLoggerProvider logs)
    {
        _database = database;
        _services = services;
        Clock = clock;
        Data = data;
        Figi = figi;
        Xetra = xetra;
        Frankfurt = frankfurt;
        Logs = logs;
    }

    public MutableClock Clock { get; }

    /// <summary>A cache of its own, for the handlers a test builds by hand (the application's is in the host).</summary>
    public Microsoft.Extensions.Caching.Memory.IMemoryCache Cache { get; } = new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());

    public FakeMarketData Data { get; }

    public FakeFigi Figi { get; }

    public FakeXetra Xetra { get; }

    public FakeFrankfurt Frankfurt { get; }

    public CapturingLoggerProvider Logs { get; }

    public FakeFundamentals Fundamentals => _services.GetRequiredService<FakeFundamentals>();

    public FakeLeis Leis => _services.GetRequiredService<FakeLeis>();

    public FakeSec Sec => _services.GetRequiredService<FakeSec>();

    public FakeEsef Esef => _services.GetRequiredService<FakeEsef>();

    public FakeWikidata Wikidata => _services.GetRequiredService<FakeWikidata>();

    public IServiceProvider Services => _services;

    public MarketRefreshService Refresh => _services.GetRequiredService<MarketRefreshService>();

    public MarketRefreshProcessor Processor => _services.GetRequiredService<MarketRefreshProcessor>();

    public ExchangeCalendar Calendar => _services.GetRequiredService<ExchangeCalendar>();

    public InstrumentDataLoader Loader => _services.GetRequiredService<InstrumentDataLoader>();

    public static async Task<MarketHarness> CreateAsync(PostgresFixture postgres, DateTimeOffset now, MarketSeed? seed = null, Action<MarketOptions>? configure = null, bool withoutSqlLogs = false)
    {
        var database = await TestDatabase.CreateAsync(postgres);
        var clock = new MutableClock { Now = now };
        var data = new FakeMarketData();
        var figi = new FakeFigi();
        var xetra = new FakeXetra();
        var frankfurt = new FakeFrankfurt();
        var logs = new CapturingLoggerProvider();
        var options = new MarketOptions();
        configure?.Invoke(options);

        var services = new ServiceCollection();
        // A test that measures memory leaves out the SQL text (the batched inserts are megabytes) the provider would otherwise keep.
        services.AddLogging(b =>
        {
            b.AddProvider(logs);
            if (withoutSqlLogs)
            {
                b.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
            }
        });
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<AmbientTenantContext>();
        services.AddSingleton<ITenantContext>(sp => sp.GetRequiredService<AmbientTenantContext>());
        services.AddDbContext<MottainaiDbContext>(o => o.UseNpgsql(database.ConnectionString).UseSnakeCaseNamingConvention());
        services.AddSingleton<IOptions<MarketOptions>>(Options.Create(options));
        services.AddSingleton<IMarketDataProvider>(data);
        services.AddSingleton<ISymbolResolver>(figi);
        services.AddSingleton<IXetraInstrumentSource>(xetra);
        services.AddSingleton<IFrankfurtInstrumentSource>(frankfurt);
        var fundamentals = new FakeFundamentals();
        var leis = new FakeLeis();
        services.AddSingleton(fundamentals);
        services.AddSingleton<IFundamentalsSource>(fundamentals);
        services.AddSingleton(leis);
        services.AddSingleton<IIssuerLeiSource>(leis);
        var sec = new FakeSec();
        services.AddSingleton(sec);
        services.AddSingleton<ISecFilingsSource>(sec);
        var esef = new FakeEsef();
        services.AddSingleton(esef);
        services.AddSingleton<IEuropeanFilingsSource>(esef);
        var wikidata = new FakeWikidata();
        services.AddSingleton(wikidata);
        services.AddSingleton<IWikidataIndustrySource>(wikidata);
        services.AddSingleton<IFxRateSource>(new FakeFx());
        services.AddSingleton<IAssetDescriptionSource>(new NoDescriptions());
        services.AddSingleton<IEnumerable<ICompanyProfileSource>>([]);
        services.AddSingleton<IMarketSourceHealth>(new MarketSourceHealthRecorder(clock));
        services.AddSingleton(seed ?? new MarketSeed([], []));
        services.AddSingleton<IBrokerCatalogSource, XetraSeedCatalogueSource>();
        services.AddMarketRefresh(schedulerEnabled: false, workerEnabled: false);

        return new MarketHarness(database, services.BuildServiceProvider(), clock, data, figi, xetra, frankfurt, logs);
    }

    public TestDatabase Database => _database;

    public MottainaiDbContext NewContext() => _database.NewContext();

    /// <summary>The explorer reads the family's analyses too, so it needs a scope; these tests have no family, and the system scope reads none.</summary>
    public IDisposable AsSystem() => _database.AsSystem();

    /// <summary>An active instrument with a Yahoo symbol (the state the refresh works from).</summary>
    public async Task<Guid> AddInstrumentAsync(string key, string? symbol, string? venue, AssetClass assetClass = AssetClass.Stock, string? isin = null)
    {
        await using var db = NewContext();
        var instrument = new MarketInstrument { Key = key, Isin = isin, Name = key, AssetClass = assetClass, AssetClassOrigin = ClassOrigin.Rule, SearchText = key.ToLowerInvariant(), IsActive = true, Venue = venue };
        db.MarketInstruments.Add(instrument);
        if (symbol is not null)
        {
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = instrument.Id, Provider = "yahoo", Symbol = symbol, Origin = SymbolOrigin.Seed });
        }

        await db.SaveChangesAsync();

        return instrument.Id;
    }

    public static List<DailyBar> Bars(DateOnly first, int count, decimal close, decimal adjFactor = 1m) =>
        [.. Enumerable.Range(0, count).Select(i => new DailyBar(first.AddDays(i), close, close + 1, close - 1, close + i, (close + i) * adjFactor, 1000))];

    public ValueTask DisposeAsync()
    {
        Cache.Dispose();

        return new(Task.WhenAll(_services.DisposeAsync().AsTask(), _database.DisposeAsync().AsTask()));
    }
}
