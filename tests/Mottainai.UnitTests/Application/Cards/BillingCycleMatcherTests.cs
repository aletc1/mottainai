using System.Globalization;
using Mottainai.Web.Application.Cards;

namespace Mottainai.UnitTests.Application.Cards;

public class BillingCycleMatcherTests
{
    private static DateOnly D(string date) => DateOnly.Parse(date, CultureInfo.InvariantCulture);

    private static CardCharge Bill(string date, decimal amount) => new(D(date), amount);

    private static CardPurchase Spent(string date, decimal amount) => new(D(date), -amount);

    [Fact]
    public void ACycleThatClosesMidMonth_IsFound_WithoutKnowingTheDay()
    {
        var checks = BillingCycleMatcher.Match(
            [Bill("2026-03-01", 30m), Bill("2026-04-01", 77m)],
            [Spent("2026-01-20", 10m), Spent("2026-02-18", 20m), Spent("2026-02-19", 37m), Spent("2026-03-18", 40m), Spent("2026-03-19", 5m)]);

        checks.Select(c => c.Status).ShouldBe([CycleStatus.Matched, CycleStatus.Matched]);
        checks[0].From.ShouldBe(D("2026-01-20"));
        checks[0].To.ShouldBe(D("2026-02-18"));
        checks[1].From.ShouldBe(D("2026-02-19"));
        checks[1].To.ShouldBe(D("2026-03-18"));
    }

    [Fact]
    public void ARefundLeftForTheNextBill_IsCarried()
    {
        var checks = BillingCycleMatcher.Match(
            [Bill("2026-06-01", 100m), Bill("2026-07-01", 60m)],
            [Spent("2026-05-10", 100m), new CardPurchase(D("2026-05-28"), 40m), Spent("2026-06-10", 100m)]);

        checks.Select(c => c.Status).ShouldBe([CycleStatus.Matched, CycleStatus.Matched]);
    }

    [Fact]
    public void ABillSplitInTwoLines_IsOneBill()
    {
        var checks = BillingCycleMatcher.Match([Bill("2026-08-01", 20m), Bill("2026-08-02", 30m)], [Spent("2026-07-15", 50m)]);

        checks.ShouldHaveSingleItem().Status.ShouldBe(CycleStatus.Matched);
    }

    [Fact]
    public void AMissingUpload_SaysNoDetail_AndAPartialOneDiffers()
    {
        var checks = BillingCycleMatcher.Match([Bill("2026-03-01", 50m), Bill("2026-05-01", 80m)], [Spent("2026-02-10", 20m)]);

        checks[0].Status.ShouldBe(CycleStatus.Differs);
        checks[0].Purchases.ShouldBe(20m);
        checks[1].Status.ShouldBe(CycleStatus.NoDetail);
    }
}
