using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary><c>Market:Fundamentals</c>: what the nightly fundamentals refresh covers and how hard it works.</summary>
public sealed class FundamentalsOptions
{
    /// <summary>The ranking's size threshold (euros). A stock below it, or whose cap is unknown, is not in the universe.</summary>
    public decimal MinMarketCapEur { get; set; } = 300_000_000m;

    /// <summary>The regions whose stocks Yahoo's fundamentals are fetched for; empty means every region. Once the official bulk sources carry the US and Europe (INV-5) this is narrowed to what they do not reach.</summary>
    public HomeRegion[] Regions { get; set; } = [];

    /// <summary>A stock's fundamentals are fetched again after this long (and on demand when someone opens it).</summary>
    public TimeSpan StaleAfter { get; set; } = TimeSpan.FromDays(7);

    /// <summary>A market cap read longer ago than this is read again (the batched quote makes it cheap). Five days, so the Sunday and Monday nights (both before the funnel's Monday 06:00 window) can each read it again, and a price is never older than the funnel's seven-day limit unless both nights fail.</summary>
    public TimeSpan MarketCapMaxAge { get; set; } = TimeSpan.FromDays(5);

    /// <summary>A stock whose scheduled results date passed this recently, and which was fetched before it, goes first.</summary>
    public TimeSpan EarningsPriorityWindow { get; set; } = TimeSpan.FromDays(10);

    /// <summary>A stock whose last attempt failed is not tried again before this (a symbol Yahoo does not know would otherwise be asked for every night).</summary>
    public TimeSpan FailureBackoff { get; set; } = TimeSpan.FromDays(3);

    /// <summary>The job stops at this and reports what it did: the processor runs due runs one after another and a long night would delay the next window.</summary>
    public TimeSpan RunTimeBudget { get; set; } = TimeSpan.FromMinutes(70);

    /// <summary>Stocks given a home symbol per night (OpenFIGI answers ten ISINs a call at its own pace).</summary>
    public int SymbolsPerRun { get; set; } = 400;

    /// <summary>Stocks moved from a German or other composite line to their home line per night.</summary>
    public int SymbolMigrationsPerRun { get; set; } = 60;

    /// <summary>Stocks whose market cap is read again per night (batched quotes, 50 symbols a call).</summary>
    public int MarketCapsPerRun { get; set; } = 3000;

    /// <summary>Cap on the fundamentals fetched per night, over and above the time budget (0 = the budget alone decides).</summary>
    public int MaxFetchesPerRun { get; set; }
}
