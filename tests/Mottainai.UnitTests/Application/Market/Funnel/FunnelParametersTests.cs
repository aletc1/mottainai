using Microsoft.Extensions.Configuration;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class FunnelParametersTests
{
    [Fact]
    public void ARegionListedTwice_IsRankedOnce()
    {
        new FunnelParameters { Regions = [HomeRegion.US, HomeRegion.US, HomeRegion.Europe] }.RankedRegions.ShouldBe([HomeRegion.US, HomeRegion.Europe]);
    }

    [Fact]
    public void TheHashDoesNotChangeBetweenInstances_AndIgnoresTheOrderOfTheRegions()
    {
        new FunnelParameters().Hash().ShouldBe(new FunnelParameters().Hash());
        (new FunnelParameters { Regions = [HomeRegion.Europe, HomeRegion.US] }).Hash().ShouldBe(new FunnelParameters().Hash());
    }

    [Fact]
    public void AnyNumberThatChangesTheResult_ChangesTheHash()
    {
        var baseline = new FunnelParameters().Hash();

        (new FunnelParameters { MinYears = 5 }).Hash().ShouldNotBe(baseline);
        (new FunnelParameters { DiscountRate = 0.1m }).Hash().ShouldNotBe(baseline);
        (new FunnelParameters { Regions = [HomeRegion.US, HomeRegion.Europe, HomeRegion.Japan] }).Hash().ShouldNotBe(baseline);
    }

    [Fact]
    public void WhatIsKeptAfterwardsIsNotPartOfTheHash() => (new FunnelParameters { MetricsRetentionRuns = 5 }).Hash().ShouldBe(new FunnelParameters().Hash());

    [Fact]
    public void TheDefaultsAreTheOnesOfTheDesign()
    {
        var p = new FunnelParameters();

        (p.MinMarketCapEur, p.MinYears, p.FcfWindow, p.FcfPositiveYears, p.MaxNetDebtToEbitda, p.MaxShareGrowth).ShouldBe((300_000_000m, 4, 5, 4, 3m, 0.02m));
        (p.MinPeers, p.FocusSize, p.MaxPerSectorGlobal, p.DiscountRate, p.MetricsRetentionRuns).ShouldBe((15, 30, 5, 0.09m, 26));
        p.RankedRegions.ShouldBe([HomeRegion.US, HomeRegion.Europe]);
    }

    [Fact]
    public void TheParametersBindFromConfiguration_WithTheDefaultsWhereNothingIsSet()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Funnel:MinYears"] = "5",
            ["Funnel:DiscountRate"] = "0.1",
            ["Funnel:Regions:0"] = "Japan",
            ["Funnel:Regions:1"] = "Canada",
        }).Build();

        var bound = configuration.GetSection("Funnel").Get<FunnelParameters>()!;

        (bound.MinYears, bound.DiscountRate, bound.FcfWindow, bound.MinPeers).ShouldBe((5, 0.1m, 5, 15));
        bound.RankedRegions.ShouldBe([HomeRegion.Japan, HomeRegion.Canada]);
    }

    [Fact]
    public void TheParametersSurviveTheJsonTheyAreStoredAs()
    {
        var p = new FunnelParameters { MinYears = 6, Regions = [HomeRegion.Japan] };

        var back = FunnelJson.Read<FunnelParameters>(FunnelJson.Write(p))!;

        back.Hash().ShouldBe(p.Hash());
        back.RankedRegions.ShouldBe([HomeRegion.Japan]);
    }
}
