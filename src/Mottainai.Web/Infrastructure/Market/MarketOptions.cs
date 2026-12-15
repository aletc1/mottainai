using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Funnel;
using System.Globalization;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market;

public sealed class MarketOptions
{
    public const string SectionName = "Market";

    /// <summary>
    /// Yahoo Finance has no official API and its terms allow personal use only: while Mottainai is a private family app this stays on. Turn it off before
    /// opening the app to other families (the provider then answers <c>personal-use-disabled</c>).
    /// </summary>
    public bool AllowPersonalUseSources { get; set; } = true;

    /// <summary>Instruments that may be added by ISIN in a rolling 24 hours (a search for a stock the catalogue does not list). 0 turns the lookup off.</summary>
    public int IsinLookupsPerDay { get; set; } = 20;

    /// <summary>Sent to the sources that ask to be identified (Wikimedia, SEC-style). Generic on purpose: never a person's name or e-mail.</summary>
    public string UserAgent { get; set; } = "Mottainai-market/1.0 (private family finance app)";

    public ApiKeyOptions Finnhub { get; set; } = new();

    public ApiKeyOptions Fmp { get; set; } = new();

    public ApiKeyOptions OpenFigi { get; set; } = new();

    /// <summary>Turns the scheduler (which only queues runs) off: tests and local work. The worker is unaffected.</summary>
    public bool SchedulerEnabled { get; set; } = true;

    public bool WorkerEnabled { get; set; } = true;

    /// <summary>How long after a venue closes its end-of-day refresh runs, so the closing prices are final.</summary>
    public TimeSpan EodDelay { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>How late a window may still be planned after a restart or a deployment.</summary>
    public TimeSpan CatchUp { get; set; } = TimeSpan.FromHours(6);

    /// <summary>How long a 1-minute intraday series and a live quote of an open market are served before the source is asked again.</summary>
    public TimeSpan IntradayTtl { get; set; } = TimeSpan.FromSeconds(60);

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(60);

    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan LeaseRenewal { get; set; } = TimeSpan.FromMinutes(1);

    public int MaxAttempts { get; set; } = 3;

    /// <summary>A profile, a description or the dividend figures older than this are fetched again when the page is viewed.</summary>
    public TimeSpan ProfileMaxAge { get; set; } = TimeSpan.FromDays(30);

    /// <summary>How many of the most popular instruments the nightly warm-up keeps ready (symbol, profile, description).</summary>
    public int WarmupCount { get; set; } = 200;

    /// <summary>The currencies whose ECB rates are kept (for the € / $ toggle and for converting a history quoted in another currency).</summary>
    public string[] FxCurrencies { get; set; } =
    [
        "USD", "GBP", "CHF", "JPY", "SEK", "DKK", "NOK", "CAD", "AUD", "HKD", "SGD", "NZD", "KRW",
        // The currencies companies keep their accounts in (INV-4), all published by the ECB. Taiwan's dollar is not: a company reporting in it has no conversion, which the pages say.
        "CNY", "INR", "BRL", "ZAR", "MXN", "PLN", "CZK", "HUF", "ILS", "THB", "IDR", "MYR", "PHP", "TRY", "RON", "ISK",
    ];

    public FundamentalsOptions Fundamentals { get; set; } = new();

    /// <summary><c>Market:Sec</c> (INV-5): the SEC's contact, its hosts and how hard the nightly run works.</summary>
    public SecOptions Sec { get; set; } = new();

    /// <summary><c>Market:Esef</c> (INV-5 part B): how hard the nightly run works on the European register of annual reports.</summary>
    public EsefOptions Esef { get; set; } = new();

    /// <summary><c>Market:Funnel</c> (INV-6): the numbers of the weekly screen. They are stored with each run, and a change between two runs is recorded.</summary>
    public FunnelParameters Funnel { get; set; } = new();

    /// <summary><c>Market:Checks</c> (INV-7): the thresholds of the warning checks. They are stored with each run, and a change between two runs is recorded.</summary>
    public CheckParameters Checks { get; set; } = new();

    /// <summary><c>Market:TradingHours:{MIC}</c> (INV-7): the hours "Before you place an order" reads, on top of <see cref="TradingHours.Defaults"/>.</summary>
    public Dictionary<string, TradingHoursOptions> TradingHours { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, ExchangeOptions> Exchanges { get; set; } = new(StringComparer.Ordinal);

    /// <summary><c>Market:HomeMarkets</c>: a market's region, OpenFIGI codes or Yahoo suffix, on top of <see cref="HomeMarkets"/>' defaults.</summary>
    [ConfigurationKeyName("HomeMarkets")]
    public Dictionary<string, HomeMarketOptions> HomeMarketOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, MarketSourceOptions> Sources { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The source's settings: what is configured, with the defaults underneath.</summary>
    public MarketSourceOptions Source(string source)
    {
        var defaults = MarketSourceDefaults.For(source);
        if (!Sources.TryGetValue(source, out var configured))
        {
            return defaults;
        }

        return new MarketSourceOptions
        {
            BaseUrl = configured.BaseUrl ?? defaults.BaseUrl,
            RequestsPerMinute = configured.RequestsPerMinute ?? defaults.RequestsPerMinute,
            UserAgent = configured.UserAgent ?? defaults.UserAgent,
            CookieUrl = configured.CookieUrl ?? defaults.CookieUrl,
            CsvUrl = configured.CsvUrl ?? defaults.CsvUrl,
            WikidataUrl = configured.WikidataUrl ?? defaults.WikidataUrl,
            ArticleUrl = configured.ArticleUrl ?? defaults.ArticleUrl,
            PageUrl = configured.PageUrl ?? defaults.PageUrl,
        };
    }

    /// <summary>The home markets: the defaults, with <c>Market:HomeMarkets</c> on top.</summary>
    public IReadOnlyDictionary<string, HomeMarket> HomeMarketTable()
    {
        var table = new Dictionary<string, HomeMarket>(HomeMarkets.Defaults(), StringComparer.OrdinalIgnoreCase);
        foreach (var (mic, o) in HomeMarketOverrides)
        {
            var current = table.GetValueOrDefault(mic);
            table[mic] = new HomeMarket(mic.ToUpperInvariant(), o.Region ?? current?.Region ?? HomeRegion.Other, o.ExchCodes ?? current?.ExchCodes ?? [], o.Suffix ?? current?.Suffix ?? string.Empty);
        }

        return table;
    }

    /// <summary>The trading hours of every venue: the defaults, with <c>Market:Exchanges</c> on top.</summary>
    public IReadOnlyDictionary<string, ExchangeSchedule> Schedules()
    {
        var schedules = new Dictionary<string, ExchangeSchedule>(ExchangeSchedules.Defaults(), StringComparer.Ordinal);
        foreach (var (venue, o) in Exchanges)
        {
            var current = schedules.GetValueOrDefault(venue);
            var zone = o.TimeZone is { } id ? MarketTimeZones.Resolve(id) : current?.Zone ?? throw new InvalidOperationException($"Market:Exchanges:{venue} needs a TimeZone.");
            schedules[venue] = new ExchangeSchedule(
                zone,
                o.Open is { } open ? TimeOnly.Parse(open, CultureInfo.InvariantCulture) : current?.Open ?? TimeOnly.MinValue,
                o.Close is { } close ? TimeOnly.Parse(close, CultureInfo.InvariantCulture) : current?.Close ?? TimeOnly.MinValue,
                current?.Days ?? ExchangeSchedules.Weekdays,
                o.AllDay ?? current?.AllDay ?? false);
        }

        return schedules;
    }

    /// <summary>The trading hours of every market that has any: the defaults, with <c>Market:TradingHours</c> on top.</summary>
    public IReadOnlyDictionary<string, TradingSession> TradingSessions()
    {
        var sessions = new Dictionary<string, TradingSession>(Application.Market.TradingHours.Defaults(), StringComparer.OrdinalIgnoreCase);
        foreach (var (mic, o) in TradingHours)
        {
            var current = sessions.GetValueOrDefault(mic);
            var zone = o.TimeZone is { } id ? MarketTimeZones.Resolve(id) : current?.Zone ?? throw new InvalidOperationException($"Market:TradingHours:{mic} needs a TimeZone.");
            sessions[mic] = new TradingSession(
                zone,
                o.Open is { } open ? TimeOnly.Parse(open, CultureInfo.InvariantCulture) : current?.Open ?? throw new InvalidOperationException($"Market:TradingHours:{mic} needs an Open time."),
                o.Close is { } close ? TimeOnly.Parse(close, CultureInfo.InvariantCulture) : current?.Close ?? throw new InvalidOperationException($"Market:TradingHours:{mic} needs a Close time."),
                o.BreakStart is { } bs ? TimeOnly.Parse(bs, CultureInfo.InvariantCulture) : current?.BreakStart,
                o.BreakEnd is { } be ? TimeOnly.Parse(be, CultureInfo.InvariantCulture) : current?.BreakEnd);
        }

        return sessions;
    }
}
