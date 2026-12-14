using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class PercentileTests
{
    [Fact]
    public void TheWorstIsZero_TheBestIsHundred_TiesShareTheMidRank()
    {
        var ranker = new PercentileRanker([1m, 2m, 2m, 3m, 4m], higherIsBetter: true);

        ranker.Rank(1m).ShouldBe(0m);
        ranker.Rank(4m).ShouldBe(100m);
        ranker.Rank(2m).ShouldBe(37.5m); // one worse and half of the tie: 1.5 of 4
        ranker.Rank(3m).ShouldBe(75m);
    }

    [Fact]
    public void WhenLowerIsBetter_TheOrderFlips()
    {
        var ranker = new PercentileRanker([1m, 2m, 3m], higherIsBetter: false);

        ranker.Rank(1m).ShouldBe(100m);
        ranker.Rank(3m).ShouldBe(0m);
    }

    [Fact]
    public void ASetOfOneIsFifty_AndAllEqualValuesAreFifty()
    {
        new PercentileRanker([5m], true).Rank(5m).ShouldBe(50m);
        new PercentileRanker([5m, 5m, 5m], true).Rank(5m).ShouldBe(50m);
    }

    [Fact]
    public void ASectorWithFewerThanMinPeers_IsRankedAgainstEveryone_AndSaysSo()
    {
        var peers = new SectorPeers(
            [("big", 1m), ("big", 2m), ("big", 3m), ("small", 10m)], higherIsBetter: true, minPeers: 3);

        peers.Rank("big", 3m).ShouldBe((100m, "sector")); // the best of its three
        peers.Rank("small", 10m).ShouldBe((100m, "all")); // the best of everyone
    }
}
