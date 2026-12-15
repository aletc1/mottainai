using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.UnitTests.Application.Market.Checks;

public class CheckParametersTests
{
    [Fact]
    public void TheHash_IsStable_AndChangesWithAnyThreshold()
    {
        new CheckParameters().Hash().ShouldBe(new CheckParameters().Hash());
        new CheckParameters().Hash().Length.ShouldBe(16);
        new CheckParameters { DebtAlert = 4m }.Hash().ShouldNotBe(new CheckParameters().Hash());
        new CheckParameters { QualityLow = 15m }.Hash().ShouldNotBe(new CheckParameters().Hash());
    }

    [Fact]
    public void WhatOnlyDecidesWhatIsLoaded_IsNotPartOfTheHash() =>
        new CheckParameters { HistoryWarmupPerRun = 5 }.Hash().ShouldBe(new CheckParameters().Hash());

    [Fact]
    public void TheDefaults_AreTheOnesOfTheDesign()
    {
        var p = new CheckParameters();

        (p.GoodReturn, p.PeAboveAverage, p.DebtWarn, p.DebtAlert, p.DilutionWarn, p.DilutionAlert).ShouldBe((0.09m, 0.30m, 2m, 3m, 0.01m, 0.02m));
        (p.PayoutWarn, p.PayoutAlert, p.VolatilityAlert, p.RiseWarn, p.RiseAlert, p.FallWarn, p.FallAlert).ShouldBe((0.70m, 1.00m, 1.5m, 0.30m, 0.60m, 0.20m, 0.40m));
        (p.ReportWarnMonths, p.ReportAlertMonths, p.PriceAlertDays, p.SessionEdgeMinutes).ShouldBe((12, 18, 7, 15));
    }
}
