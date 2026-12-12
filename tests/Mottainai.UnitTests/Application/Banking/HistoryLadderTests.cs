using Mottainai.Web.Application.Banking;

namespace Mottainai.UnitTests.Application.Banking;

public class HistoryLadderTests
{
    [Fact]
    public void Windows_AreDeepestFirstAndNeverInTheFuture()
    {
        var today = new DateOnly(2026, 12, 12);

        var windows = HistoryLadder.Windows(today);

        windows.Select(w => w.Label).ShouldBe(["10y", "5y", "2y", "1y", "90d"]);
        windows.Select(w => w.DateFrom).ShouldBe(windows.Select(w => w.DateFrom).Order());
        windows[0].DateFrom.ShouldBe(new DateOnly(2016, 12, 12));
        windows[^1].DateFrom.ShouldBe(today.AddDays(-90));
        windows.ShouldAllBe(w => w.DateFrom < today);
    }
}
