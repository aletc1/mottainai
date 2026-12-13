using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>"Today" is the date in the family's time zone (Madrid unless set), not the UTC date: late on the last day of a month, a family in Madrid is already in the next one.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DashboardTimeZoneTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANewFamily_IsInMadrid_SoTheCurrentMonthTurnsOverWithTheLocalDate()
    {
        // 23:30 UTC on 31 March is 01:30 on 1 April in Madrid (summer time).
        H.Clock.Now = new DateTimeOffset(2026, 3, 31, 23, 30, 0, TimeSpan.Zero);

        var overview = await OverviewAsync(Scope());

        overview.From.ShouldBe(D("2026-04-01"));
        overview.To.ShouldBe(D("2026-04-30"));
        overview.InProgress.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task InWinter_TheOffsetIsOneHour()
    {
        H.Clock.Now = new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);

        var overview = await OverviewAsync(Scope());

        overview.From.ShouldBe(D("2027-01-01"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFamilyInAnotherZone_KeepsItsOwnDate()
    {
        await H.QueryAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(Ct);
            tenant.TimeZone = "UTC";
            await db.SaveChangesAsync(Ct);

            return tenant.Id;
        });
        H.Clock.Now = new DateTimeOffset(2026, 3, 31, 23, 30, 0, TimeSpan.Zero);

        var overview = await OverviewAsync(Scope());

        overview.From.ShouldBe(D("2026-03-01"));
        overview.To.ShouldBe(D("2026-03-31"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheCategoryBreakdown_UsesTheSameDate()
    {
        H.Clock.Now = new DateTimeOffset(2026, 3, 31, 23, 30, 0, TimeSpan.Zero);

        var breakdown = await BreakdownAsync(Scope());

        breakdown.From.ShouldBe(D("2026-04-01"));
    }
}
