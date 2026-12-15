using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// Every threshold of the warning checks (<c>Market:Checks:*</c>). Stored with each run (as JSON, a hash and a version that rises when the hash changes). Separate from <see cref="Funnel.FunnelParameters"/> on purpose: a change here must not stamp
/// the funnel's movements with a change of the screen. Fractions are fractions (0.09 is 9 %); percentiles run 0 to 100.
/// </summary>
public sealed record CheckParameters
{
    /// <summary>An implied return at or above this is fine (the discount rate of the valuation range).</summary>
    public decimal GoodReturn { get; init; } = 0.09m;

    /// <summary>How far above its own average the price-to-earnings may be before it is a warning (0.30 is 30 %); an alert is above the average by more than this.</summary>
    public decimal PeAboveAverage { get; init; } = 0.30m;

    public int PeHistoryMinPoints { get; init; } = 3;

    public int PeHistoryMaxYears { get; init; } = 10;

    public int FcfWindow { get; init; } = 5;

    public int FcfMinYears { get; init; } = 3;

    /// <summary>A year-on-year change of the operating margin smaller than this (in fractions: 0.005 is half a point) counts as stable.</summary>
    public decimal MarginTolerance { get; init; } = 0.005m;

    public int MarginWindow { get; init; } = 5;

    public int MarginFallsWarn { get; init; } = 2;

    public int MarginFallsAlert { get; init; } = 3;

    public decimal QualityOk { get; init; } = 50m;

    public decimal QualityAverage { get; init; } = 33m;

    public decimal QualityLow { get; init; } = 10m;

    public decimal DebtWarn { get; init; } = 2m;

    public decimal DebtAlert { get; init; } = 3m;

    public int ShareGrowthYears { get; init; } = 3;

    public decimal DilutionWarn { get; init; } = 0.01m;

    public decimal DilutionAlert { get; init; } = 0.02m;

    public decimal PayoutWarn { get; init; } = 0.70m;

    public decimal PayoutAlert { get; init; } = 1.00m;

    public decimal VolatilityWarn { get; init; } = 1.0m;

    public decimal VolatilityAlert { get; init; } = 1.5m;

    public int MinRegionPeersForVolatility { get; init; } = 30;

    public decimal RiseWarn { get; init; } = 0.30m;

    public decimal RiseAlert { get; init; } = 0.60m;

    public decimal FallWarn { get; init; } = 0.20m;

    public decimal FallAlert { get; init; } = 0.40m;

    public int ReportWarnMonths { get; init; } = 12;

    public int ReportAlertMonths { get; init; } = 18;

    public int PriceAlertDays { get; init; } = 7;

    /// <summary>The most recent fiscal years a compound growth rate (CAGR) looks at, and the fewest years that must lie between its first and last point (INV-7b).</summary>
    public int GrowthWindow { get; init; } = 5;

    public int GrowthMinSpan { get; init; } = 3;

    /// <summary>A yearly growth of revenue at or above this is fine; from zero to it, a warning; a fall, an alert.</summary>
    public decimal RevenueGrowthOk { get; init; } = 0.08m;

    public decimal EpsGrowthOk { get; init; } = 0.10m;

    /// <summary>The tax rate the ROIC uses for a year with no usable pre-tax income and income tax: a labelled assumption, never a measured figure.</summary>
    public decimal NotionalTaxRate { get; init; } = 0.25m;

    public decimal RoicOk { get; init; } = 0.10m;

    public decimal RoicWarn { get; init; } = 0.05m;

    public decimal RoicVeryHigh { get; init; } = 0.20m;

    /// <summary>The return a year must reach to count in "years with a good ROIC", over the last <see cref="RoicWindow"/> years (at least <see cref="RoicMinYears"/> known).</summary>
    public decimal RoicGood { get; init; } = 0.12m;

    public int RoicWindow { get; init; } = 5;

    public int RoicMinYears { get; init; } = 3;

    public decimal RoeOk { get; init; } = 0.15m;

    public decimal RoeWarn { get; init; } = 0.08m;

    public decimal NetMarginOk { get; init; } = 0.10m;

    /// <summary>The price-to-earnings band: between low and high is fine, a little outside (up to the alert) a warning, beyond it an alert.</summary>
    public decimal PeBandLow { get; init; } = 5m;

    public decimal PeBandHigh { get; init; } = 30m;

    public decimal PeBandAlert { get; init; } = 50m;

    /// <summary>Operating income over interest paid: at or above the first is fine, below the second an alert.</summary>
    public decimal CoverageOk { get; init; } = 5m;

    public decimal CoverageAlert { get; init; } = 2m;

    /// <summary>The initial screen (INV-7b), one threshold per criterion. They are the method's own numbers, apart from the checks' bands: the screen is deliberately stricter and is never a check level.</summary>
    public decimal ScreenMinMarketCapUsd { get; init; } = 5_000_000_000m;

    public decimal ScreenRevenueGrowth { get; init; } = 0.08m;

    public decimal ScreenEpsGrowth { get; init; } = 0.10m;

    public decimal ScreenRoic { get; init; } = 0.15m;

    public decimal ScreenRoe { get; init; } = 0.15m;

    public decimal ScreenNetMargin { get; init; } = 0.10m;

    /// <summary>Net debt over EBITDA must be below this (net cash passes).</summary>
    public decimal ScreenMaxNetDebtEbitda { get; init; } = 2m;

    public decimal ScreenPeLow { get; init; } = 5m;

    public decimal ScreenPeHigh { get; init; } = 30m;

    /// <summary>Minutes at the start and at the end of a session that "Before you place an order" warns about.</summary>
    public int SessionEdgeMinutes { get; init; } = 15;

    public decimal CoreSatelliteMinPct { get; init; } = 5m;

    public decimal CoreSatelliteMaxPct { get; init; } = 10m;

    /// <summary>How many stocks the nightly warm-up loads history for; the history is what the P/E average, the fall, the volatility and the 12-month moves need.</summary>
    public int HistoryWarmupPerRun { get; init; } = 100;

    /// <summary>The parameters as one canonical line (fixed order, invariant culture, trailing zeros removed): what is hashed and what the run stores. <c>HistoryWarmupPerRun</c> only decides what is loaded, not a result, so it is not part of it.</summary>
    public string Canonical() =>
        string.Join(';',
            N("goodReturn", GoodReturn), N("peAboveAverage", PeAboveAverage), N("peHistoryMinPoints", PeHistoryMinPoints), N("peHistoryMaxYears", PeHistoryMaxYears),
            N("fcfWindow", FcfWindow), N("fcfMinYears", FcfMinYears), N("marginTolerance", MarginTolerance), N("marginWindow", MarginWindow), N("marginFallsWarn", MarginFallsWarn),
            N("marginFallsAlert", MarginFallsAlert), N("qualityOk", QualityOk), N("qualityAverage", QualityAverage), N("qualityLow", QualityLow), N("debtWarn", DebtWarn),
            N("debtAlert", DebtAlert), N("shareGrowthYears", ShareGrowthYears), N("dilutionWarn", DilutionWarn), N("dilutionAlert", DilutionAlert), N("payoutWarn", PayoutWarn),
            N("payoutAlert", PayoutAlert), N("volatilityWarn", VolatilityWarn), N("volatilityAlert", VolatilityAlert), N("minRegionPeersForVolatility", MinRegionPeersForVolatility),
            N("riseWarn", RiseWarn), N("riseAlert", RiseAlert), N("fallWarn", FallWarn), N("fallAlert", FallAlert), N("reportWarnMonths", ReportWarnMonths),
            N("reportAlertMonths", ReportAlertMonths), N("priceAlertDays", PriceAlertDays), N("sessionEdgeMinutes", SessionEdgeMinutes),
            N("coreSatelliteMinPct", CoreSatelliteMinPct), N("coreSatelliteMaxPct", CoreSatelliteMaxPct),
            N("growthWindow", GrowthWindow), N("growthMinSpan", GrowthMinSpan), N("revenueGrowthOk", RevenueGrowthOk), N("epsGrowthOk", EpsGrowthOk), N("notionalTaxRate", NotionalTaxRate),
            N("roicOk", RoicOk), N("roicWarn", RoicWarn), N("roicVeryHigh", RoicVeryHigh), N("roicGood", RoicGood), N("roicWindow", RoicWindow), N("roicMinYears", RoicMinYears),
            N("roeOk", RoeOk), N("roeWarn", RoeWarn), N("netMarginOk", NetMarginOk), N("peBandLow", PeBandLow), N("peBandHigh", PeBandHigh), N("peBandAlert", PeBandAlert),
            N("coverageOk", CoverageOk), N("coverageAlert", CoverageAlert),
            N("screenMinMarketCapUsd", ScreenMinMarketCapUsd), N("screenRevenueGrowth", ScreenRevenueGrowth), N("screenEpsGrowth", ScreenEpsGrowth), N("screenRoic", ScreenRoic), N("screenRoe", ScreenRoe),
            N("screenNetMargin", ScreenNetMargin), N("screenMaxNetDebtEbitda", ScreenMaxNetDebtEbitda), N("screenPeLow", ScreenPeLow), N("screenPeHigh", ScreenPeHigh));

    public string Hash() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical())))[..16];

    private static string N(string name, decimal value) => name + "=" + value.ToString("0.############################", CultureInfo.InvariantCulture);
}
