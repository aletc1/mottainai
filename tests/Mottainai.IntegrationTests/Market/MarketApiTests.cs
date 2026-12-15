using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

public class MarketApiTests(PostgresFixture postgres)
{
    // Wednesday 2026-01-14, 18:00 UTC: Xetra has closed.
    private static readonly DateTimeOffset Closed = new(2026, 1, 14, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task AddAsync(MarketHarness harness, string key, string name, AssetClass assetClass, int? rank = null, string[]? derivatives = null, string? ticker = null, bool active = true)
    {
        await using var db = harness.NewContext();
        db.MarketInstruments.Add(new MarketInstrument
        {
            Key = key,
            Isin = key.Length == 12 ? key : null,
            Name = name,
            AssetClass = assetClass,
            AssetClassOrigin = ClassOrigin.Rule,
            DisplayTicker = ticker,
            PopularityRank = rank,
            Derivatives = derivatives ?? [],
            SearchText = SearchText.Normalise(name, ticker, key),
            IsActive = active,
        });
        await db.SaveChangesAsync(Ct);
    }

    private static SearchInstrumentsHandler Search(MarketHarness harness) => new(harness.NewContext(), harness.Clock, harness.Cache);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheExplorer_OrdersByPopularityThenName_AndTheCountsFollowTheSearchNotTheType()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        using var system = harness.AsSystem();
        await AddAsync(harness, "DE0000000001", "Zeta AG", AssetClass.Stock, rank: 1, ticker: "ZET");
        await AddAsync(harness, "DE0000000002", "Alfa AG", AssetClass.Stock, ticker: "ALF");
        await AddAsync(harness, "DE0000000003", "Beta AG", AssetClass.Stock, ticker: "BET");
        await AddAsync(harness, "IE0000000001", "Mundo ETF", AssetClass.Etp, rank: 2, derivatives: ["Warrants"]);
        await AddAsync(harness, "bitcoin", "Bitcoin", AssetClass.Crypto, rank: 3);
        await AddAsync(harness, "DE0000000009", "Retirada AG", AssetClass.Stock, active: false);

        var all = (await Search(harness).Handle(new SearchInstruments(null, null, false, 1, 10), Ct)).Value!;
        var stocks = (await Search(harness).Handle(new SearchInstruments(null, "stock", false, 1, 10), Ct)).Value!;
        var withDerivatives = (await Search(harness).Handle(new SearchInstruments(null, null, true, 1, 10), Ct)).Value!;

        all.Items.Select(i => i.Name).ShouldBe(["Zeta AG", "Mundo ETF", "Bitcoin", "Alfa AG", "Beta AG"]);
        all.Total.ShouldBe(5);
        all.Counts["all"].ShouldBe(5);
        all.Counts["stock"].ShouldBe(3);
        all.Counts["etp"].ShouldBe(1);
        all.Counts["crypto"].ShouldBe(1);
        all.Counts["cash"].ShouldBe(0);
        stocks.Items.Select(i => i.Name).ShouldBe(["Zeta AG", "Alfa AG", "Beta AG"]);
        stocks.Total.ShouldBe(3);
        stocks.Counts["all"].ShouldBe(5);
        withDerivatives.Items.Select(i => i.Name).ShouldBe(["Mundo ETF"]);
        withDerivatives.Counts["all"].ShouldBe(1);
        all.Items[1].AssetClass.ShouldBe("etp");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSearch_FindsByNameTickerAndIsin_IgnoringCaseAndAccents()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        using var system = harness.AsSystem();
        await AddAsync(harness, "ES0000000001", "Iberdrola Energía", AssetClass.Stock, ticker: "IBE1");
        await AddAsync(harness, "DE0000000002", "Otra AG", AssetClass.Stock, ticker: "OTR");

        async Task<IReadOnlyList<string>> Find(string q) => (await Search(harness).Handle(new SearchInstruments(q, null, false, 1, 10), Ct)).Value!.Items.Select(i => i.Name).ToList();

        (await Find("energia")).ShouldBe(["Iberdrola Energía"]);
        (await Find("IBE1")).ShouldBe(["Iberdrola Energía"]);
        (await Find("es0000000001")).ShouldBe(["Iberdrola Energía"]);
        (await Find("iberdrola ibe1")).ShouldBe(["Iberdrola Energía"]);
        (await Find("nada")).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APercentSignInTheSearch_IsLiteral_NotAWildcard()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        using var system = harness.AsSystem();
        await AddAsync(harness, "DE0000000001", "Alfa AG", AssetClass.Stock);

        (await Search(harness).Handle(new SearchInstruments("%", null, false, 1, 10), Ct)).Value!.Items.ShouldBeEmpty();
        (await Search(harness).Handle(new SearchInstruments("_", null, false, 1, 10), Ct)).Value!.Items.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Paging_IsStable_AndLimited()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        using var system = harness.AsSystem();
        for (var i = 1; i <= 5; i++)
        {
            await AddAsync(harness, $"DE000000000{i}", $"Empresa {i}", AssetClass.Stock, rank: i);
        }

        var second = (await Search(harness).Handle(new SearchInstruments(null, null, false, 2, 2), Ct)).Value!;

        second.Items.Select(i => i.Name).ShouldBe(["Empresa 3", "Empresa 4"]);
        second.Total.ShouldBe(5);
        (await Search(harness).Handle(new SearchInstruments(null, null, false, 1, 101), Ct)).Code.ShouldBe("invalid-page");
        (await Search(harness).Handle(new SearchInstruments(null, null, false, 0, 10), Ct)).Code.ShouldBe("invalid-page");
        (await Search(harness).Handle(new SearchInstruments(null, "bonds", false, 1, 10), Ct)).Code.ShouldBe("invalid-type");
    }

    private static async Task<(MarketHarness Harness, Guid Id)> StockWithHistoryAsync(PostgresFixture postgres, int days = 400)
    {
        var harness = await MarketHarness.CreateAsync(postgres, Closed);
        var id = await harness.AddInstrumentAsync("DE0000000001", "AAA.DE", "XETR", AssetClass.Stock, "DE0000000001");
        // Business days only, ending on Wednesday 2026-01-14 (the last completed session).
        var dates = Enumerable.Range(0, days * 2).Select(i => new DateOnly(2026, 1, 14).AddDays(-i)).Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Take(days).Reverse().ToList();
        var bars = dates.Select((d, i) => new DailyBar(d, 100m + i, 101m + i, 99m + i, 100m + i, (100m + i) / 2, 1000)).ToList();
        harness.Data.Histories["AAA.DE"] = new DailyHistory("AAA.DE", "EUR", "Xetra", bars, [new DividendEvent(new DateOnly(2025, 6, 1), 1.5m)]);
        harness.Data.Quotes["AAA.DE"] = new QuoteSnapshot("AAA.DE", 499m, 2m, 0.4m, 497m, 500m, 80m, 510m, 497m, 12345, "Xetra", "EUR", null);

        return (harness, id);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAssetPage_LoadsWhatIsMissing_AndShowsOnlyTheBlocksOfItsClass()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres);
        await using var _ = harness;
        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var page = (await handler.Handle(new GetInstrument("DE0000000001", null), Ct)).Value!;

        page.Blocks.ShouldBe(["checks", "funnel", "chart", "quote", "risk", "simulator", "dividends", "keyData", "annualAccounts", "about", "analysis", "catalogue"]);
        page.Quote!.Price.ShouldBe(499m);
        page.Quote.Currency.ShouldBe("EUR");
        page.Quote.MarketOpen.ShouldBeFalse();
        page.Risk.Keys.Order().ShouldBe(["PriceOnly", "TotalReturn"]);
        page.Risk["PriceOnly"].YearsOfHistory.ShouldBeGreaterThan(1m);
        page.Dividends!.Events.Count.ShouldBe(1);
        page.BrokerUrl.ShouldNotBeNull();
        page.BrokerUrl.ShouldContain("DE0000000001");
        harness.Data.HistoryCalls.ShouldBe(1);
        harness.Data.QuoteCalls.ShouldBe(1);
    }

    private static FundamentalsData Accounts() => new(
        "yahoo-fundamentals",
        [
            new FundamentalsYear(new DateOnly(2024, 12, 31), "EUR", new Dictionary<string, decimal> { [FundamentalFigures.Revenue] = 1000m, [FundamentalFigures.NetIncome] = 100m }, true),
            new FundamentalsYear(new DateOnly(2025, 12, 31), "EUR", new Dictionary<string, decimal> { [FundamentalFigures.Revenue] = 1200m, [FundamentalFigures.NetIncome] = 130m }, true),
        ],
        new FundamentalsSnapshot(null, null, null, null, "EUR", new DateOnly(2025, 12, 31), null, "Industrials", "Specialty Industrial Machinery"));

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAssetPage_LoadsTheAnnualAccountsOnce_ShowsThemInTheAccountsCurrencyOrConverted_AndClassifiesTheStock()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres);
        await using var _ = harness;
        harness.Fundamentals.BySymbol["AAA.DE"] = Accounts();
        await using (var db = harness.NewContext())
        {
            db.FxRates.Add(new FxRate { RateDate = new DateOnly(2024, 12, 30), Currency = "USD", EurRate = 1.0m, Source = "ECB" });
            db.FxRates.Add(new FxRate { RateDate = new DateOnly(2025, 12, 30), Currency = "USD", EurRate = 1.25m, Source = "ECB" });
            await db.SaveChangesAsync(Ct);
        }

        GetInstrumentHandler Handler() => new(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);
        var own = (await Handler().Handle(new GetInstrument("DE0000000001", null), Ct)).Value!;
        var usd = (await Handler().Handle(new GetInstrument("DE0000000001", "USD"), Ct)).Value!;

        own.AnnualAccounts!.Currency.ShouldBe("EUR");
        own.AnnualAccounts.Converted.ShouldBeFalse();
        own.AnnualAccounts.Years.Select(y => y.FiscalYear).ShouldBe([2024, 2025]);
        own.AnnualAccounts.Years[1].Revenue.ShouldBe(1200m);
        own.AnnualAccounts.Years[1].OperatingIncome.ShouldBeNull(); // not given: no data, never zero
        own.AnnualAccounts.PersonalUse.ShouldBeTrue();
        own.KeyData!.SectorKey.ShouldBe("industrials");
        own.KeyData.ClassificationOrigin.ShouldBe("Yahoo");
        // Each year at the rate of its own year end: 1000 EUR at 1.00 and 1200 EUR at 1.25.
        usd.AnnualAccounts!.Converted.ShouldBeTrue();
        usd.AnnualAccounts.Years.Select(y => y.Revenue).ShouldBe([1000m, 1500m]);
        harness.Fundamentals.Calls.ShouldBe(1); // the second visit found it fresh
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAssetPage_WithThePersonalUseSwitchOff_AsksNoOneForAccounts_AndSaysWhy()
    {
        var harness = await MarketHarness.CreateAsync(postgres, Closed, configure: o => o.AllowPersonalUseSources = false);
        await using var _ = harness;
        await harness.AddInstrumentAsync("DE0000000001", "AAA.DE", "XETR", AssetClass.Stock, "DE0000000001");
        harness.Fundamentals.Failure = new MarketSourceException("yahoo-fundamentals", "personal-use-disabled");
        harness.Data.Failure = new MarketSourceException("yahoo", "personal-use-disabled");

        var page = (await new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock).Handle(new GetInstrument("DE0000000001", null), Ct)).Value!;

        page.AnnualAccounts.ShouldBeNull();
        page.Notices.ShouldContain("fundamentals:personal-use-disabled");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhenTheSourceFails_ThePageStillAnswers_WithTheStoredDataAndANotice()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres);
        await using var _ = harness;
        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);
        (await handler.Handle(new GetInstrument("DE0000000001", null), Ct)).IsSuccess.ShouldBeTrue();

        // The quote is stale now and the source is rate limited: the stored quote is shown with a notice.
        harness.Clock.Now = harness.Clock.Now.AddDays(1).AddHours(-8);
        harness.Data.Failure = new MarketSourceException("yahoo", "rate-limited");
        var page = (await new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock).Handle(new GetInstrument("DE0000000001", null), Ct)).Value!;

        page.Quote!.Price.ShouldBe(499m);
        page.Notices.ShouldContain(n => n.EndsWith(":rate-limited", StringComparison.Ordinal));
        page.Risk.ShouldNotBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnknownOrMalformedKey_IsNotFound_AndNothingIsFetched()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        (await handler.Handle(new GetInstrument("DE0000000001", null), Ct)).Code.ShouldBe("instrument-not-found");
        (await handler.Handle(new GetInstrument("../etc", null), Ct)).Code.ShouldBe("instrument-not-found");
        (await handler.Handle(new GetInstrument("DE0000000001", "GBP"), Ct)).Code.ShouldBe("invalid-currency");
        harness.Data.HistoryCalls.ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACashAccount_ShowsItsOwnText_AndFetchesNothing()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        await AddAsync(harness, "cash-trade-republic", "Cuenta remunerada", AssetClass.Cash);
        await using (var db = harness.NewContext())
        {
            var id = await db.MarketInstruments.Where(i => i.Key == "cash-trade-republic").Select(i => i.Id).SingleAsync(Ct);
            db.AssetDescriptions.Add(new MarketAssetDescription { InstrumentId = id, Language = "es", Title = "Cuenta remunerada", Text = "Texto propio", SourceUrl = string.Empty, Licence = "Propio" });
            await db.SaveChangesAsync(Ct);
        }

        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);
        var page = (await handler.Handle(new GetInstrument("cash-trade-republic", null), Ct)).Value!;

        page.Blocks.ShouldBe(["about", "analysis", "catalogue"]);
        page.Quote.ShouldBeNull();
        page.About!.Text.ShouldBe("Texto propio");
        page.Notices.ShouldBeEmpty();
        harness.Data.HistoryCalls.ShouldBe(0);
        harness.Data.QuoteCalls.ShouldBe(0);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("1M", 22)]
    [InlineData("6M", 131)]
    [InlineData("1Y", 262)]
    [InlineData("MAX", 400)]
    public async Task TheHistory_CutsTheRangeBackFromTheLastBar(string range, int expectedPoints)
    {
        var (harness, _) = await StockWithHistoryAsync(postgres);
        await using var _ = harness;
        var handler = new GetInstrumentHistoryHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var history = (await handler.Handle(new GetInstrumentHistory("DE0000000001", range, null, null), Ct)).Value!;

        history.Points.Count.ShouldBeInRange(expectedPoints - 2, expectedPoints + 2);
        history.Points[^1].At.Date.ShouldBe(new DateTime(2026, 1, 14));
        history.Currency.ShouldBe("EUR");
        history.Basis.ShouldBe("TotalReturn");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBasis_PicksTheAdjustedCloseOrThePrice()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres, days: 30);
        await using var _ = harness;
        var handler = new GetInstrumentHistoryHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var total = (await handler.Handle(new GetInstrumentHistory("DE0000000001", "MAX", "TotalReturn", null), Ct)).Value!;
        var price = (await handler.Handle(new GetInstrumentHistory("DE0000000001", "MAX", "PriceOnly", null), Ct)).Value!;

        price.Points[^1].Value.ShouldBe(129m);
        total.Points[^1].Value.ShouldBe(64.5m);
        (await handler.Handle(new GetInstrumentHistory("DE0000000001", "MAX", "Nope", null), Ct)).Code.ShouldBe("invalid-basis");
        (await handler.Handle(new GetInstrumentHistory("DE0000000001", "2Y", null, null), Ct)).Code.ShouldBe("invalid-range");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheCurrencyToggle_ConvertsDayByDay_AndSaysWhatTheSourceQuoted()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres, days: 10);
        await using var _ = harness;
        await using (var db = harness.NewContext())
        {
            // 1 EUR = 2 USD until the 8th, 4 USD after: the conversion uses each day's rate.
            for (var d = new DateOnly(2025, 12, 20); d <= new DateOnly(2026, 1, 14); d = d.AddDays(1))
            {
                db.FxRates.Add(new FxRate { RateDate = d, Currency = "USD", EurRate = d < new DateOnly(2026, 1, 8) ? 2m : 4m, Source = "ecb" });
            }

            await db.SaveChangesAsync(Ct);
        }

        var handler = new GetInstrumentHistoryHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);
        var native = (await handler.Handle(new GetInstrumentHistory("DE0000000001", "MAX", "PriceOnly", null), Ct)).Value!;
        var dollars = (await handler.Handle(new GetInstrumentHistory("DE0000000001", "MAX", "PriceOnly", "USD"), Ct)).Value!;

        dollars.Currency.ShouldBe("USD");
        dollars.OriginalCurrency.ShouldBe("EUR");
        dollars.Notice.ShouldBeNull();
        dollars.Points.Count.ShouldBe(native.Points.Count);
        dollars.Points[^1].Value.ShouldBe(native.Points[^1].Value * 4m);
        dollars.Points[0].Value.ShouldBe(native.Points[0].Value * 2m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WithoutRates_TheConversionIsRefused_AndTheSeriesStaysInItsOwnCurrency()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres, days: 10);
        await using var _ = harness;
        var handler = new GetInstrumentHistoryHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var history = (await handler.Handle(new GetInstrumentHistory("DE0000000001", "MAX", "PriceOnly", "USD"), Ct)).Value!;

        history.Currency.ShouldBe("EUR");
        history.Notice.ShouldBe("fx-unavailable");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheIntradayRange_UsesTheIntradayBars_AndSaysWhetherTheMarketIsOpen()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres, days: 10);
        await using var _ = harness;
        harness.Clock.Now = new DateTimeOffset(2026, 1, 14, 10, 0, 0, TimeSpan.Zero);
        harness.Data.Intraday["AAA.DE"] = new IntradaySeries("AAA.DE", "EUR", [new IntradayBar(new DateTimeOffset(2026, 1, 14, 8, 0, 0, TimeSpan.Zero), 100m, 101m, 99m, 100.5m, 10), new IntradayBar(new DateTimeOffset(2026, 1, 14, 8, 1, 0, TimeSpan.Zero), 100.5m, 102m, 100m, 101.5m, 10)]);
        var handler = new GetInstrumentHistoryHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var history = (await handler.Handle(new GetInstrumentHistory("DE0000000001", "1D", null, null), Ct)).Value!;

        history.MarketOpen.ShouldBeTrue();
        history.Points.Select(p => p.Value).ShouldBe([100.5m, 101.5m]);
        history.Notice.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSimulation_CountsTheContributions_AndRefusesWhatIsOutOfBounds()
    {
        var (harness, _) = await StockWithHistoryAsync(postgres);
        await using var _ = harness;
        var handler = new GetSimulationHandler(harness.NewContext(), harness.Loader);

        var simulation = (await handler.Handle(new GetSimulation("DE0000000001", 1000m, 200m, 1, null, null), Ct)).Value!;

        simulation.Result.Months.ShouldBe(12);
        simulation.Result.Contributed.ShouldBe(1000m + 12 * 200m);
        simulation.Result.StartMonth.ShouldBe(new DateOnly(2025, 2, 1));
        simulation.Currency.ShouldBe("EUR");
        (await handler.Handle(new GetSimulation("DE0000000001", -1m, 200m, 1, null, null), Ct)).Code.ShouldBe("invalid-simulation");
        (await handler.Handle(new GetSimulation("DE0000000001", 0m, 0m, 1, null, null), Ct)).Code.ShouldBe("invalid-simulation");
        (await handler.Handle(new GetSimulation("DE0000000001", 100m, 0m, 31, null, null), Ct)).Code.ShouldBe("invalid-simulation");
        (await handler.Handle(new GetSimulation("DE0000000009", 100m, 0m, 1, null, null), Ct)).Kind.ShouldBe(ErrorKind.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ReturnsInEuros_AreComputedFromTheConvertedSeries_NotScaledFromTheDollarOnes()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        await harness.AddInstrumentAsync("XX0000000011", "USA", "XNYS", AssetClass.Stock, "XX0000000011");
        // 400 business days from the 1st of January 2025, one dollar higher each day: 100 -> 499.
        harness.Data.Histories["USA"] = new DailyHistory("USA", "USD", "NYSE", MarketHarness.Bars(new DateOnly(2025, 1, 1), 400, 100m), []);
        harness.Data.Quotes["USA"] = new QuoteSnapshot("USA", 499m, null, null, null, null, null, null, 498m, null, "NYSE", "USD", null);
        await using (var db = harness.NewContext())
        {
            // The euro is worth 1 dollar for the first half of the series and 2 for the second: the euro series gains far less than the dollar one.
            for (var d = new DateOnly(2024, 12, 1); d <= new DateOnly(2026, 2, 28); d = d.AddDays(1))
            {
                db.FxRates.Add(new FxRate { RateDate = d, Currency = "USD", EurRate = d < new DateOnly(2025, 8, 1) ? 1m : 2m, Source = "ecb" });
            }

            await db.SaveChangesAsync(Ct);
        }

        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);
        var native = (await handler.Handle(new GetInstrument("XX0000000011", null), Ct)).Value!.Risk["PriceOnly"];
        var euros = (await new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock).Handle(new GetInstrument("XX0000000011", "EUR"), Ct)).Value!.Risk["PriceOnly"];

        native.Currency.ShouldBe("USD");
        euros.Currency.ShouldBe("EUR");
        euros.TotalReturn.ShouldNotBeNull();
        native.TotalReturn.ShouldNotBeNull();
        euros.TotalReturn.Value.ShouldBeLessThan(native.TotalReturn.Value / 2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnAFirstVisit_AFundWithALongHistoryAndNoDividendsIsAccumulating()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        await harness.AddInstrumentAsync("XX0000000006", "ACC.DE", "XETR", AssetClass.Etp, "XX0000000006");
        // 600 daily bars and no dividend event: the history has to be stored before the page can tell.
        harness.Data.Histories["ACC.DE"] = new DailyHistory("ACC.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2024, 1, 1), 600, 100m), []);
        harness.Data.Quotes["ACC.DE"] = new QuoteSnapshot("ACC.DE", 100m, null, null, null, null, null, null, 99m, null, "Xetra", "EUR", null);
        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var page = (await handler.Handle(new GetInstrument("XX0000000006", null), Ct)).Value!;

        page.Dividends!.Distribution.ShouldBe("accumulating");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIndex_HasNoBuyButtonData_ButShowsAPage()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Closed);
        await harness.AddInstrumentAsync("dax", "^GDAXI", "XETR", AssetClass.Index);
        harness.Data.Histories["^GDAXI"] = new DailyHistory("^GDAXI", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2025, 12, 1), 30, 100m), []);
        harness.Data.Quotes["^GDAXI"] = new QuoteSnapshot("^GDAXI", 130m, null, null, null, null, null, null, 129m, null, "Xetra", "EUR", null);
        var handler = new GetInstrumentHandler(harness.NewContext(), harness.Loader, harness.Calendar, harness.Clock);

        var page = (await handler.Handle(new GetInstrument("dax", null), Ct)).Value!;

        page.CannotBeBought.ShouldBeTrue();
        page.BrokerUrl.ShouldBeNull();
        page.Blocks.ShouldNotContain("dividends");
    }
}
