using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;

namespace Mottainai.IntegrationTests.Market;

public class OfficialAccountsStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Night = new(2026, 12, 15, 1, 0, 0, TimeSpan.Zero);

    private static OfficialAccounts Accounts(params (string Name, decimal Value)[] figures) => new(
        [new OfficialYearVersion(2025, new DateOnly(2025, 12, 31), "EUR", figures.ToDictionary(f => f.Name, f => f.Value), true, new DateOnly(2026, 3, 1), "0001-26-000001", "ESEF", new Dictionary<string, FigureNote>())],
        null, false);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AReReadOfTheSameFiling_ThatNowCarriesTheTaxFigures_ReplacesTheVersionAndKeepsTheOldRowAsHistory()
    {
        var database = await TestDatabase.CreateAsync(postgres);
        await using var db = database.NewContext();
        var company = new OfficialCompany { Source = MarketSources.Esef, Identifier = "529900ABCDEFGHIJKL01", Name = "Acme" };
        db.OfficialCompanies.Add(company);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var before = Accounts((FundamentalFigures.Revenue, 1000m), (FundamentalFigures.NetIncome, 100m));
        (await OfficialAccountsStore.ApplyAsync(db, company, MarketSources.Esef, before, Night, TestContext.Current.CancellationToken)).Added.ShouldBe(1);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        // The same accession, read again with the two new figures (the concept map learned them).
        var after = Accounts((FundamentalFigures.Revenue, 1000m), (FundamentalFigures.NetIncome, 100m), (FundamentalFigures.PretaxIncome, 130m), (FundamentalFigures.IncomeTaxExpense, 30m));
        var result = await OfficialAccountsStore.ApplyAsync(db, company, MarketSources.Esef, after, Night.AddDays(1), TestContext.Current.CancellationToken);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        (result.Added, result.Superseded).ShouldBe((1, 1));

        await using var check = database.NewContext();
        var rows = await check.FundamentalYears.Where(y => y.CompanyId == company.Id).OrderBy(y => y.FetchedAt).ToListAsync(TestContext.Current.CancellationToken);
        rows.Count.ShouldBe(2);
        rows[0].SupersededAt.ShouldNotBeNull();
        rows[0].PretaxIncome.ShouldBeNull();
        rows[1].SupersededAt.ShouldBeNull();
        (rows[1].PretaxIncome, rows[1].IncomeTaxExpense).ShouldBe((130m, 30m));

        // A third read with nothing new only confirms.
        var again = await OfficialAccountsStore.ApplyAsync(db, company, MarketSources.Esef, after, Night.AddDays(2), TestContext.Current.CancellationToken);
        (again.Added, again.Superseded).ShouldBe((0, 0));
    }
}
