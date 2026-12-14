using Mottainai.Web.Application.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>An in-memory Yahoo: whatever the test puts in it, with a count of the calls it received (a test asserts how often the source was asked). Synthetic data only.</summary>
internal sealed class FakeMarketData : IMarketDataProvider
{
    private int _historyCalls;
    private int _quoteCalls;
    private int _intradayCalls;

    public Dictionary<string, DailyHistory> Histories { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, QuoteSnapshot> Quotes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, IntradaySeries> Intraday { get; } = new(StringComparer.OrdinalIgnoreCase);

    public MarketSourceException? Failure { get; set; }

    /// <summary>Something that is not a source error (a bug): its message carries a sentinel the log must never show.</summary>
    public Exception? Crash { get; set; }

    public TimeSpan HistoryDelay { get; set; }

    public int HistoryCalls => _historyCalls;

    public int QuoteCalls => _quoteCalls;

    public int IntradayCalls => _intradayCalls;

    public Task<IReadOnlyList<QuoteSnapshot>> GetQuotesAsync(IReadOnlyList<string> symbols, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _quoteCalls);
        if (Crash is not null)
        {
            throw Crash;
        }

        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.FromResult<IReadOnlyList<QuoteSnapshot>>([.. symbols.Where(Quotes.ContainsKey).Select(s => Quotes[s])]);
    }

    public async Task<DailyHistory> GetDailyHistoryAsync(string symbol, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _historyCalls);
        if (HistoryDelay > TimeSpan.Zero)
        {
            await Task.Delay(HistoryDelay, cancellationToken);
        }

        if (Failure is not null)
        {
            throw Failure;
        }

        return Histories.TryGetValue(symbol, out var history) ? history : throw new MarketSourceException("yahoo", "not-found");
    }

    public Task<IntradaySeries> GetIntradayAsync(string symbol, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _intradayCalls);

        return Intraday.TryGetValue(symbol, out var series) ? Task.FromResult(series) : throw new MarketSourceException("yahoo", "not-found");
    }

    public Task<DividendStats?> GetDividendStatsAsync(string symbol, CancellationToken cancellationToken) => Task.FromResult<DividendStats?>(null);
}

internal sealed class FakeFigi : ISymbolResolver
{
    public Dictionary<string, FigiListing[]> ByIsin { get; } = new(StringComparer.OrdinalIgnoreCase);

    public MarketSourceException? Failure { get; set; }

    public Task<IReadOnlyList<IReadOnlyList<FigiListing>>> ResolveIsinsAsync(IReadOnlyList<string> isins, CancellationToken cancellationToken) =>
        Failure is not null ? throw Failure : Task.FromResult<IReadOnlyList<IReadOnlyList<FigiListing>>>([.. isins.Select(i => (IReadOnlyList<FigiListing>)(ByIsin.TryGetValue(i, out var l) ? l : []))]);
}

internal sealed class FakeXetra : IXetraInstrumentSource
{
    public List<XetraInstrument> Instruments { get; } = [];

    public Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<XetraInstrument>>([.. Instruments]);
}

internal sealed class FakeFrankfurt : IFrankfurtInstrumentSource
{
    public List<XetraInstrument> Instruments { get; } = [];

    public Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<XetraInstrument>>([.. Instruments]);
}

internal sealed class FakeFx : IFxRateSource
{
    public Task<IReadOnlyList<FxRatesDay>> GetLatestAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<FxRatesDay>>([new FxRatesDay(new DateOnly(2026, 1, 14), new Dictionary<string, decimal> { ["USD"] = 1.2m, ["ZZZ"] = 9m })]);

    public Task<IReadOnlyList<FxRatesDay>> GetHistoryAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<FxRatesDay>>([new FxRatesDay(new DateOnly(2026, 1, 13), new Dictionary<string, decimal> { ["USD"] = 1.19m }), new FxRatesDay(new DateOnly(2026, 1, 14), new Dictionary<string, decimal> { ["USD"] = 1.2m, ["ZZZ"] = 9m })]);
}

internal sealed class NoDescriptions : IAssetDescriptionSource
{
    public Task<AssetDescription?> GetAsync(string? isin, string? wikidataId, CancellationToken cancellationToken) => Task.FromResult<AssetDescription?>(null);
}

internal sealed class FakeFundamentals : IFundamentalsSource
{
    private int _calls;

    public Dictionary<string, FundamentalsData> BySymbol { get; } = new(StringComparer.OrdinalIgnoreCase);

    public MarketSourceException? Failure { get; set; }

    public List<string> Asked { get; } = [];

    public int Calls => _calls;

    public Task<FundamentalsData> GetAsync(string symbol, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        lock (Asked)
        {
            Asked.Add(symbol);
        }

        if (Failure is not null)
        {
            throw Failure;
        }

        return BySymbol.TryGetValue(symbol, out var data) ? Task.FromResult(data) : throw new MarketSourceException("yahoo-fundamentals", "not-found");
    }
}

internal sealed class FakeLeis : IIssuerLeiSource
{
    public Dictionary<string, string> ByIsin { get; } = new(StringComparer.Ordinal);

    public Task<IReadOnlyDictionary<string, string>> GetLeisAsync(IReadOnlySet<string> isins, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(ByIsin.Where(p => isins.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value));
}
