using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>A family on a fixed day (15 March 2026) with writes straight to the table, so a test can lay out a history in a few lines and read the dashboard back through the real handlers.</summary>
public abstract class DashboardTestBase(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    protected static readonly DateTimeOffset Today = new(2026, 3, 15, 12, 0, 0, TimeSpan.Zero);

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        H.Clock.Now = Today;
    }

    protected static DateOnly D(string date) => DateOnly.Parse(date, CultureInfo.InvariantCulture);

    protected static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    protected static DashboardScope Scope(string? from = null, string? to = null, Guid? holder = null, bool joint = false) =>
        new(from is null ? null : D(from), to is null ? null : D(to), holder, joint);

    protected async Task<DashboardOverviewDto> OverviewAsync(DashboardScope? scope = null)
    {
        var result = await H.AskAsync(m => m.Send(new GetDashboardOverview(scope ?? Scope("2026-03-01", "2026-03-31")), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    protected async Task<CategoryBreakdownDto> BreakdownAsync(DashboardScope? scope = null)
    {
        var result = await H.AskAsync(m => m.Send(new GetCategoryBreakdown(scope ?? Scope("2026-03-01", "2026-03-31")), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    /// <summary>A movement written as the sync and the rules would have left it: its category and type already set.</summary>
    protected Task<Guid> AddAsync(decimal amount, string date, Guid? category = null, MovementType? type = null, TransactionStatus status = TransactionStatus.Booked, string currency = "EUR", Guid? account = null) =>
        H.QueryAsync(async db =>
        {
            var transaction = TenantTestData.NewTransaction(account ?? H.AccountId, Guid.NewGuid().ToString("N"), amount, D(date), "movement", status: status);
            transaction.Amount = new Money(amount, Currency.Of(currency));
            transaction.CategoryId = category;
            transaction.MovementType = type ?? (amount < 0 ? MovementType.Expense : MovementType.Income);
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync(Ct);

            return transaction.Id;
        });

    /// <summary>A second member and an account the two of them hold half each.</summary>
    protected async Task<(Guid MemberId, Guid JointAccountId)> AddMemberWithJointAccountAsync()
    {
        Guid memberId;
        using (Database.AsSystem())
        {
            await using var db = Database.NewContext();
            var user = TenantTestData.NewUser($"member-{Guid.NewGuid():N}");
            db.Users.Add(user);
            await db.SaveChangesAsync(Ct);
            memberId = user.Id;
        }

        var jointId = await H.QueryAsync(async db =>
        {
            db.TenantMembers.Add(new TenantMember { UserId = memberId, Role = MemberRole.Member });
            var connection = await db.BankConnections.FirstAsync(Ct);
            var joint = TenantTestData.NewAccount(connection.Id, $"joint-{Guid.NewGuid():N}");
            db.BankAccounts.Add(joint);
            await db.SaveChangesAsync(Ct);
            db.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = joint.Id, UserId = H.UserId, Share = 0.5m });
            db.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = joint.Id, UserId = memberId, Share = 0.5m });
            await db.SaveChangesAsync(Ct);

            return joint.Id;
        });

        return (memberId, jointId);
    }

    protected static CurrencyOverviewDto Eur(DashboardOverviewDto overview) => overview.Currencies.Single(c => c.Currency == "EUR");

    protected async Task<Guid> RootAsync(string key) => await CategoryIdAsync(key);
}
