using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market;

public class FundamentalsPlanningTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 1, 45, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 14);
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);
    private static readonly TimeSpan Window = TimeSpan.FromDays(10);
    private static readonly TimeSpan Backoff = TimeSpan.FromDays(3);

    private static FundamentalsCandidate Stock(string symbol, decimal? capEur = 500_000_000m, HomeRegion? region = HomeRegion.Europe, string? securityType = "Common Stock", DateTimeOffset? fetched = null,
        DateOnly? next = null, DateTimeOffset? attempt = null, string? error = null, bool active = true, AssetClass assetClass = AssetClass.Stock, string? industry = null) =>
        new(Guid.NewGuid(), symbol, active, assetClass, region, securityType, capEur, fetched, attempt, error, next, industry);

    [Fact]
    public void TheUniverse_IsActiveOrdinaryStocksAtOrAboveTheCap_InTheRegionsAsked()
    {
        FundamentalsUniverse.Includes(Stock("A"), 300_000_000m, []).ShouldBeTrue();
        FundamentalsUniverse.Includes(Stock("A", capEur: 300_000_000m), 300_000_000m, []).ShouldBeTrue(); // at the threshold
        FundamentalsUniverse.Includes(Stock("A", capEur: 299_999_999m), 300_000_000m, []).ShouldBeFalse();
        FundamentalsUniverse.Includes(Stock("A", capEur: null), 300_000_000m, []).ShouldBeFalse(); // unknown is not "big enough"
        FundamentalsUniverse.Includes(Stock("A", active: false), 300_000_000m, []).ShouldBeFalse();
        FundamentalsUniverse.Includes(Stock("A", assetClass: AssetClass.Etp), 300_000_000m, []).ShouldBeFalse();
        FundamentalsUniverse.Includes(Stock(""), 300_000_000m, []).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Common Stock", true)]
    [InlineData(null, true)] // not yet known: the nightly job fills it in
    [InlineData("REIT", true)] // excluded by the funnel's taxonomy, not by the universe
    [InlineData("ADR", false)]
    [InlineData("Singapore DR", false)]
    [InlineData("Canadian DR", false)]
    [InlineData("Closed-End Fund", false)]
    [InlineData("Preference", false)]
    public void AnythingButAnOrdinaryShare_IsOutOfTheUniverse(string? securityType, bool included) =>
        FundamentalsUniverse.Includes(Stock("A", securityType: securityType), 300_000_000m, []).ShouldBe(included);

    [Fact]
    public void ASpac_IsOutOfTheUniverse_AndTheRegionFilterRestrictsWhenGiven()
    {
        FundamentalsUniverse.Includes(Stock("A", industry: "Shell Companies"), 300_000_000m, []).ShouldBeFalse();
        FundamentalsUniverse.Includes(Stock("A", region: HomeRegion.Japan), 300_000_000m, [HomeRegion.Europe]).ShouldBeFalse();
        FundamentalsUniverse.Includes(Stock("A", region: null), 300_000_000m, [HomeRegion.Europe]).ShouldBeFalse();
        FundamentalsUniverse.Includes(Stock("A", region: HomeRegion.Europe), 300_000_000m, [HomeRegion.Europe, HomeRegion.US]).ShouldBeTrue();
        FundamentalsUniverse.Includes(Stock("A", region: HomeRegion.Japan), 300_000_000m, []).ShouldBeTrue(); // empty means every region
    }

    [Fact]
    public void ResultsJustPublished_GoFirst_ThenNeverFetchedBiggestFirst_ThenTheStaleOldestFirst()
    {
        var justReported = Stock("REPORTED", fetched: Now.AddDays(-20), next: Today.AddDays(-3));
        var neverBig = Stock("NEVER-BIG", capEur: 9_000_000_000m);
        var neverSmall = Stock("NEVER-SMALL", capEur: 400_000_000m);
        var staleOld = Stock("STALE-OLD", fetched: Now.AddDays(-30));
        var staleNew = Stock("STALE-NEW", fetched: Now.AddDays(-9));
        var fresh = Stock("FRESH", fetched: Now.AddDays(-1));

        var order = StalenessOrder.Order([fresh, staleNew, neverSmall, staleOld, justReported, neverBig], Now, Today, Week, Window, Backoff);

        order.Select(c => c.Symbol).ShouldBe(["REPORTED", "NEVER-BIG", "NEVER-SMALL", "STALE-OLD", "STALE-NEW"]);
    }

    [Fact]
    public void AResultsDate_OnlyCounts_WhenItPassedSinceTheLastFetch_AndWithinTheWindow()
    {
        // Fetched after the results date: nothing new to see (and fresh, so not stale either).
        var alreadySeen = Stock("SEEN", fetched: Now.AddDays(-1), next: Today.AddDays(-3));
        // The date passed 12 days ago, outside the 10-day window: only staleness brings it back.
        var tooOld = Stock("OLD-DATE", fetched: Now.AddDays(-20), next: Today.AddDays(-12));
        var future = Stock("FUTURE", fetched: Now.AddDays(-2), next: Today.AddDays(20));

        var order = StalenessOrder.Order([alreadySeen, tooOld, future], Now, Today, Week, Window, Backoff);

        order.Select(c => c.Symbol).ShouldBe(["OLD-DATE"]); // stale by age, not by earnings
    }

    [Fact]
    public void AStockThatFailedRecently_IsLeftAloneForTheBackoff_ThenTriedAgain()
    {
        var failed = Stock("FAILED", attempt: Now.AddDays(-1), error: "not-found");
        var retry = Stock("RETRY", attempt: Now.AddDays(-4), error: "not-found");

        StalenessOrder.Order([failed, retry], Now, Today, Week, Window, Backoff).Select(c => c.Symbol).ShouldBe(["RETRY"]);
    }

    [Fact]
    public void AStockAnOfficialSourceCarries_GoesAfterEveryOther_WhateverItsGroup()
    {
        var officialNever = Stock("OFFICIAL-NEW") with { HasOfficialAccounts = true };
        var officialStale = Stock("OFFICIAL-OLD", fetched: Now - TimeSpan.FromDays(30)) with { HasOfficialAccounts = true };
        var plainStale = Stock("PLAIN-OLD", fetched: Now - TimeSpan.FromDays(9));
        var plainNever = Stock("PLAIN-NEW", capEur: 400_000_000m);

        StalenessOrder.Order([officialNever, officialStale, plainStale, plainNever], Now, Today, Week, Window, Backoff).Select(c => c.Symbol)
            .ShouldBe(["PLAIN-NEW", "PLAIN-OLD", "OFFICIAL-NEW", "OFFICIAL-OLD"]);
    }

    [Theory]
    [InlineData("ACM.DE", ".DE", true)]
    [InlineData("ACM.F", ".DE", false)] // a Frankfurt floor line is not Xetra
    [InlineData("0700.HK", ".HK", true)]
    [InlineData("2914.T", ".T", true)]
    [InlineData("AAPL", "", true)]
    [InlineData("BRK-B", "", true)] // a share class is not a suffix
    [InlineData("ACM.DE", "", false)] // a US stock priced on its German line
    [InlineData("JAT.DE", ".T", false)] // a Tokyo stock priced on its German line
    public void ASymbol_IsOnTheHomeLine_WhenItsSuffixIsTheHomeMarkets(string symbol, string suffix, bool onHome) =>
        HomeLine.IsOnHomeLine(symbol, new HomeMarket("XXXX", HomeRegion.Other, [], suffix)).ShouldBe(onHome);

    [Fact]
    public void AMarketCapIsConvertedWithTheEcbRate_AndWithoutOneIsUnknown_NeverGuessed()
    {
        decimal? Rate(string currency) => currency switch { "USD" => 1.25m, "JPY" => 160m, _ => null };

        MarketCaps.ToEur(1_250_000_000m, "USD", Rate).ShouldBe(1_000_000_000m);
        MarketCaps.ToEur(160_000_000_000m, "jpy", Rate).ShouldBe(1_000_000_000m);
        MarketCaps.ToEur(500m, "EUR", Rate).ShouldBe(500m);
        MarketCaps.ToEur(500m, "TWD", Rate).ShouldBeNull(); // the ECB publishes no rate: stated, not guessed
        MarketCaps.ToEur(null, "USD", Rate).ShouldBeNull();
        MarketCaps.ToEur(500m, null, Rate).ShouldBeNull();
    }

    [Fact]
    public void TheAccountsAreAsFreshAsTheirLastConfirmation_NotAsTheirFirstWrite()
    {
        var first = new DateTimeOffset(2026, 1, 5, 1, 45, 0, TimeSpan.Zero);
        var confirmed = first.AddDays(70);
        var row = new MarketFundamentalYear { InstrumentId = Guid.NewGuid(), FiscalYear = 2025, PeriodEnd = new DateOnly(2025, 12, 31), Currency = "EUR", Source = "yahoo-fundamentals", FetchedAt = first, LastConfirmedAt = confirmed, Revenue = 10m };

        AnnualAccountsView.Build([row], null, new FxTable([]))!.FetchedAt.ShouldBe(confirmed);
    }
}
