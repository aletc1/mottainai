using System.Net;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The market API through the real host: who may call it, what the routes accept, and the admin run being claimed once.</summary>
public class MarketHttpTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<TestBrowser> SignInAdminAsync(AuthTestHost host)
    {
        var admin = host.NewBrowser();
        (await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-admin", AuthTestHost.AdminEmail), admin)).SignedIn.ShouldBeTrue();

        return admin;
    }

    private static async Task<TestBrowser> SignInMemberAsync(AuthTestHost host)
    {
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var member = host.NewBrowser();
        await host.OpenSessionAsync(member, family.OwnerUserId, family.TenantId);

        return member;
    }

    private static async Task AddInstrumentAsync(AuthTestHost host, string key, string name, AssetClass assetClass)
    {
        await using var db = host.Database.NewContext();
        db.MarketInstruments.Add(new MarketInstrument { Key = key, Name = name, AssetClass = assetClass, AssetClassOrigin = ClassOrigin.Seed, SearchText = SearchText.Normalise(name), IsActive = true });
        await db.SaveChangesAsync(Ct);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/market/instruments")]
    [InlineData("/api/market/instruments/cash-trade-republic")]
    [InlineData("/api/market/instruments/cash-trade-republic/history")]
    [InlineData("/api/admin/market/status")]
    [InlineData("/api/admin/market/official")]
    public async Task WithoutASession_TheMarketApi_Answers401(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        (await host.NewBrowser().GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFamilyMember_ReadsTheExplorer_ButNeverTheAdminSide()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await AddInstrumentAsync(host, "cash-trade-republic", "Cuenta remunerada", AssetClass.Cash);
        var member = await SignInMemberAsync(host);

        var response = await member.GetAsync("/api/market/instruments?q=cuenta");
        var json = await TestBrowser.ReadJsonAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        json.GetProperty("items")[0].GetProperty("key").GetString().ShouldBe("cash-trade-republic");
        json.GetProperty("counts").GetProperty("cash").GetInt32().ShouldBe(1);
        (await member.GetAsync("/api/market/instruments/cash-trade-republic")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await member.GetAsync("/api/admin/market/status")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.GetAsync("/api/admin/market/runs")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.GetAsync("/api/admin/market/official")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PostAsync("/api/admin/market/runs", new { kind = "Catalogue" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PutAsync("/api/admin/market/instruments/cash-trade-republic/asset-class", new { assetClass = "Stock" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PutAsync("/api/admin/market/instruments/cash-trade-republic/classification", new { sectorKey = "industrials" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.DeleteAsync("/api/admin/market/instruments/cash-trade-republic/classification")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PutAsync("/api/admin/market/instruments/cash-trade-republic/issuer", new { lei = "AAAAAAAAAAAAAAAAAA01" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdmin_CorrectsASector_AndGroupsShareClassesByHand_AndSeesTheCoverage()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await AddInstrumentAsync(host, "DE0000000001", "Clase A AG", AssetClass.Stock);
        await AddInstrumentAsync(host, "DE0000000002", "Clase B AG", AssetClass.Stock);
        var admin = await SignInAdminAsync(host);

        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/classification", new { sectorKey = "nonsense" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/classification", new { sectorKey = "industrials", industryKey = "no-such-industry" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/classification", new { sectorKey = "industrials" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/issuer", new { lei = "not a lei" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000002/issuer", new { sameAsKey = "DE0000000001" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // it has no issuer yet
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/issuer", new { lei = "aaaaaaaaaaaaaaaaaa01" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000002/issuer", new { sameAsKey = "DE0000000001" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using (var db = host.Database.NewContext())
        {
            var rows = await db.MarketInstruments.ToDictionaryAsync(i => i.Key, Ct);
            (rows["DE0000000002"].IssuerLei, rows["DE0000000002"].IssuerOrigin).ShouldBe(("AAAAAAAAAAAAAAAAAA01", IssuerOrigin.Manual));
            (await db.InstrumentClassifications.SingleAsync(Ct)).Origin.ShouldBe(ClassificationOrigin.Manual);
        }

        var status = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/status"));
        var coverage = status.GetProperty("coverage").EnumerateArray().Single();
        coverage.GetProperty("stocks").GetInt32().ShouldBe(2);
        coverage.GetProperty("withoutSector").GetInt32().ShouldBe(1);
        coverage.GetProperty("withSymbol").GetInt32().ShouldBe(0);

        (await admin.DeleteAsync("/api/admin/market/instruments/DE0000000001/classification")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using var check = host.Database.NewContext();
        (await check.InstrumentClassifications.AnyAsync(Ct)).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdmin_SeesTheOfficialCoverage_TheBiggestUnlinkedCompanies_AndYahooAgainstTheOfficialFigures()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await AddInstrumentAsync(host, "US0000000001", "Linked Inc", AssetClass.Stock);
        var now = DateTimeOffset.UtcNow;
        await using (var db = host.Database.NewContext())
        {
            var linked = new OfficialCompany { Source = "sec", Identifier = "0000000001", Name = "Linked Inc", Region = HomeRegion.US, InUniverse = true };
            var unlinkedBig = new OfficialCompany { Source = "sec", Identifier = "0000000002", Name = "Big Unlinked Inc", Region = HomeRegion.US, InUniverse = true, SizeBasis = "public-float", SizeEur = 9_000m };
            var unlinkedSmall = new OfficialCompany { Source = "sec", Identifier = "0000000003", Name = "Small Unlinked Inc", Region = HomeRegion.US, InUniverse = true, SizeBasis = "revenue", SizeEur = 10m };
            db.OfficialCompanies.AddRange(linked, unlinkedBig, unlinkedSmall);
            db.OfficialSourceStates.Add(new OfficialSourceState { Source = "sec", BulkReadAt = now, IndexThrough = new DateOnly(2026, 12, 7), UpdatedAt = now });
            var instrument = await db.MarketInstruments.SingleAsync(i => i.Key == "US0000000001", Ct);
            instrument.OfficialCompanyId = linked.Id;
            for (var fy = 2021; fy <= 2025; fy++)
            {
                var official = new MarketFundamentalYear { CompanyId = linked.Id, FiscalYear = fy, PeriodEnd = new DateOnly(fy, 12, 31), Currency = "USD", Source = "sec", FetchedAt = now, LastConfirmedAt = now };
                official.SetFigure(FundamentalFigures.NetIncome, 100m);
                official.SetFigure(FundamentalFigures.Revenue, 1_000m);
                db.FundamentalYears.Add(official);
            }

            var yahoo = new MarketFundamentalYear { InstrumentId = instrument.Id, FiscalYear = 2025, PeriodEnd = new DateOnly(2025, 12, 31), Currency = "USD", Source = "yahoo-fundamentals", FetchedAt = now, LastConfirmedAt = now };
            yahoo.SetFigure(FundamentalFigures.NetIncome, 150m);
            db.FundamentalYears.Add(yahoo);
            var small = new MarketFundamentalYear { CompanyId = unlinkedSmall.Id, FiscalYear = 2025, PeriodEnd = new DateOnly(2025, 12, 31), Currency = "USD", Source = "sec", FetchedAt = now, LastConfirmedAt = now };
            small.SetFigure(FundamentalFigures.Revenue, 5m);
            db.FundamentalYears.Add(small);
            await db.SaveChangesAsync(Ct);
        }

        var admin = await SignInAdminAsync(host);
        var json = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/official"));

        var row = json.GetProperty("rows").EnumerateArray().Single();
        (row.GetProperty("source").GetString(), row.GetProperty("region").GetString(), row.GetProperty("companies").GetInt32(), row.GetProperty("linked").GetInt32()).ShouldBe(("sec", "US", 2, 1));
        (row.GetProperty("fourYears").GetInt32(), row.GetProperty("fiveYears").GetInt32(), row.GetProperty("tenYears").GetInt32()).ShouldBe((1, 1, 0));
        row.GetProperty("latestYearFigures").GetProperty("revenue").GetInt32().ShouldBe(2);
        row.GetProperty("latestYearFigures").GetProperty("netIncome").GetInt32().ShouldBe(1);

        // Only companies with accounts count; the unlinked ones are listed by size, biggest first.
        json.GetProperty("unlinked").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ShouldBe(["Big Unlinked Inc", "Small Unlinked Inc"]);
        json.GetProperty("progress").EnumerateArray().Single().GetProperty("bulkInProgress").GetBoolean().ShouldBeFalse();

        var comparison = json.GetProperty("comparison");
        comparison.GetProperty("tolerance").GetDecimal().ShouldBe(0.02m);
        var figure = comparison.GetProperty("figures").EnumerateArray().Single();
        (figure.GetProperty("figure").GetString(), figure.GetProperty("pairs").GetInt32(), figure.GetProperty("within").GetInt32()).ShouldBe(("netIncome", 1, 0));
        var worst = comparison.GetProperty("worst").EnumerateArray().Single();
        (worst.GetProperty("instrumentKey").GetString(), worst.GetProperty("fiscalYear").GetInt32(), worst.GetProperty("relative").GetDecimal()).ShouldBe(("US0000000001", 2025, 0.5m));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdmin_SeesTheEuropeanCoveragePerCountry_WithGermanyAndSwitzerlandMarkedAsNotOnTheRegister()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await AddInstrumentAsync(host, "ES0000000001", "Acme SA", AssetClass.Stock);
        await AddInstrumentAsync(host, "ES0000000002", "Beta SA", AssetClass.Stock);
        await AddInstrumentAsync(host, "DE0000000003", "Gamma AG", AssetClass.Stock);
        var now = DateTimeOffset.UtcNow;
        await using (var db = host.Database.NewContext())
        {
            foreach (var stock in await db.MarketInstruments.ToListAsync(Ct))
            {
                (stock.Region, stock.Country) = (HomeRegion.Europe, stock.Key[..2]);
            }

            var company = new OfficialCompany { Source = "esef", Identifier = "AAAAAAAAAAAAAAAAAA01", Name = "Acme", Region = HomeRegion.Europe, Country = "ES", InUniverse = true };
            db.OfficialCompanies.Add(company);
            (await db.MarketInstruments.SingleAsync(i => i.Key == "ES0000000001", Ct)).OfficialCompanyId = company.Id;
            for (var fy = 2022; fy <= 2025; fy++)
            {
                db.FundamentalYears.Add(new MarketFundamentalYear { CompanyId = company.Id, FiscalYear = fy, PeriodEnd = new DateOnly(fy, 12, 31), Currency = "EUR", Source = "esef", FetchedAt = now, LastConfirmedAt = now, Revenue = 100m });
            }

            db.FundamentalYears.Add(new MarketFundamentalYear { InstrumentId = (await db.MarketInstruments.SingleAsync(i => i.Key == "DE0000000003", Ct)).Id, FiscalYear = 2025, PeriodEnd = new DateOnly(2025, 12, 31), Currency = "EUR", Source = "yahoo-fundamentals", FetchedAt = now, LastConfirmedAt = now, Revenue = 5m });
            await db.SaveChangesAsync(Ct);
        }

        var admin = await SignInAdminAsync(host);
        var json = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/official"));

        var countries = json.GetProperty("countries").EnumerateArray().ToDictionary(c => c.GetProperty("country").GetString()!);
        var es = countries["ES"];
        (es.GetProperty("stocks").GetInt32(), es.GetProperty("linked").GetInt32(), es.GetProperty("withOfficialYears").GetInt32(), es.GetProperty("withFourOfficialYears").GetInt32(), es.GetProperty("yahooOnly").GetInt32(), es.GetProperty("notOnRegister").GetBoolean())
            .ShouldBe((2, 1, 1, 1, 0, false));
        var de = countries["DE"];
        (de.GetProperty("stocks").GetInt32(), de.GetProperty("linked").GetInt32(), de.GetProperty("yahooOnly").GetInt32(), de.GetProperty("notOnRegister").GetBoolean()).ShouldBe((1, 0, 1, true));
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/market/instruments/not%20a%20key")]
    [InlineData("/api/market/instruments/de0000000001")]
    [InlineData("/api/market/instruments/DE000000001")]
    [InlineData("/api/market/instruments/x")]
    public async Task AMalformedKey_NeverReachesAHandler(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var member = await SignInMemberAsync(host);

        (await member.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnknownInstrument_IsA404ProblemWithATechnicalCode_AndBadParametersAre400()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var member = await SignInMemberAsync(host);

        var missing = await member.GetAsync("/api/market/instruments/DE0000000001");
        (await TestBrowser.ReadJsonAsync(missing)).GetProperty("title").GetString().ShouldBe("instrument-not-found");

        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await member.GetAsync("/api/market/instruments?type=bonds")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await member.GetAsync("/api/market/instruments?size=1000")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await member.GetAsync("/api/market/instruments/cash-trade-republic/history?range=7Y")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnAdminRun_IsAccepted_ThenRefusedWhileItIsActive_AndTheScopeIsValidated()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var admin = await SignInAdminAsync(host);

        (await admin.PostAsync("/api/admin/market/runs", new { kind = "Catalogue" })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "Catalogue" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "Nope" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "EndOfDay" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "EndOfDay", scope = "NOWHERE" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "EndOfDay", scope = "XETR" })).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var runs = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/runs"));
        runs.GetArrayLength().ShouldBe(2);
        runs.EnumerateArray().ShouldAllBe(r => r.GetProperty("status").GetString() == "Queued" && r.GetProperty("trigger").GetString() == "Admin");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdminSeesStatusAndIssues_AndFixesAnInstrumentByHand()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await AddInstrumentAsync(host, "DE0000000001", "Mal clasificada AG", AssetClass.Other);
        await AddInstrumentAsync(host, "DE0000000002", "Sin símbolo AG", AssetClass.Stock);
        var admin = await SignInAdminAsync(host);

        var status = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/status"));
        status.GetProperty("issueCount").GetInt32().ShouldBe(2);
        status.GetProperty("classCounts").GetProperty("other").GetInt32().ShouldBe(1);
        status.GetProperty("personalUseSources").GetBoolean().ShouldBeTrue();

        var issues = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/issues"));
        issues.GetArrayLength().ShouldBe(2);
        issues.EnumerateArray().Select(i => i.GetProperty("reason").GetString()).Order().ShouldBe(["no-symbol", "unclassified"]);

        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/asset-class", new { assetClass = "Stock" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/asset-class", new { assetClass = "Bonos" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000002/symbol", new { symbol = "SIN.DE" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000002/symbol", new { symbol = "bad symbol; drop" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await using var db = host.Database.NewContext();
        var fixedClass = db.MarketInstruments.Single(i => i.Key == "DE0000000001");
        fixedClass.AssetClass.ShouldBe(AssetClass.Stock);
        fixedClass.AssetClassOrigin.ShouldBe(ClassOrigin.Manual);
        db.InstrumentSymbols.Single().Origin.ShouldBe(SymbolOrigin.Manual);
        // Reclassified, the first one is a stock with no symbol yet; the second is fixed.
        var remaining = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/issues"));
        remaining.GetArrayLength().ShouldBe(1);
        remaining[0].GetProperty("key").GetString().ShouldBe("DE0000000001");
        remaining[0].GetProperty("reason").GetString().ShouldBe("no-symbol");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ChangingASymbol_DropsTheSeriesStoredUnderTheOldOne()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await AddInstrumentAsync(host, "DE0000000001", "Alfa AG", AssetClass.Stock);
        Guid id;
        await using (var db = host.Database.NewContext())
        {
            id = db.MarketInstruments.Single().Id;
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = id, Provider = "yahoo", Symbol = "OLD.DE", Origin = SymbolOrigin.Figi });
            db.MarketDailyBars.Add(new MarketDailyBar { InstrumentId = id, BarDate = new DateOnly(2026, 1, 2), Close = 1m, AdjClose = 1m, Source = "yahoo" });
            await db.SaveChangesAsync(Ct);
        }

        var admin = await SignInAdminAsync(host);
        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/symbol", new { symbol = "OLD.DE" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var db = host.Database.NewContext())
        {
            db.MarketDailyBars.Count(b => b.InstrumentId == id).ShouldBe(1);
        }

        (await admin.PutAsync("/api/admin/market/instruments/DE0000000001/symbol", new { symbol = "NEW.DE" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var db = host.Database.NewContext())
        {
            db.MarketDailyBars.Count(b => b.InstrumentId == id).ShouldBe(0);
            db.InstrumentSymbols.Single().Symbol.ShouldBe("NEW.DE");
        }
    }
}
