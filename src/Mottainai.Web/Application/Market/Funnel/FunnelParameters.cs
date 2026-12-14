using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// Every number the screen uses. Stored with each run (as JSON and as a hash): a change between two runs is recorded and every movement it causes says so. The defaults are the ones of the design
/// (docs/funnel.md); <c>MinYears</c> is 4 because Yahoo gives no more, so a single missing year drops a company.
/// </summary>
public sealed record FunnelParameters
{
    /// <summary>
    /// The regions that are ranked, when set (<c>Market:Funnel:Regions</c>); empty or missing means <see cref="DefaultRegions"/>. It is not defaulted here because the configuration binder appends to a default array
    /// instead of replacing it. Use <see cref="RankedRegions"/>.
    /// </summary>
    public HomeRegion[]? Regions { get; init; }

    /// <summary>US and Europe: what the data supports today (INV-4 and docs/funnel.md); Japan, Asia-Pacific and Canada have Yahoo's four years and no official source.</summary>
    public static readonly IReadOnlyList<HomeRegion> DefaultRegions = [HomeRegion.US, HomeRegion.Europe];

    /// <summary>The regions that are ranked. Others are kept out at stage 0 with the rule <c>region</c>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<HomeRegion> RankedRegions => Regions is { Length: > 0 } ? [.. Regions.Distinct()] : DefaultRegions;

    /// <summary>The parameters with the ranked regions written out, as a run stores them.</summary>
    public FunnelParameters Materialised() => this with { Regions = [.. RankedRegions] };

    public decimal MinMarketCapEur { get; init; } = 300_000_000m;

    public int MinYears { get; init; } = 4;

    public int MaxPriceAgeDays { get; init; } = 7;

    public int MaxAccountsAgeMonths { get; init; } = 18;

    public int FcfWindow { get; init; } = 5;

    public int FcfPositiveYears { get; init; } = 4;

    public decimal MaxNetDebtToEbitda { get; init; } = 3m;

    /// <summary>The largest yearly growth of the share count, as a fraction (0.02 = 2 %).</summary>
    public decimal MaxShareGrowth { get; init; } = 0.02m;

    public int ShareGrowthYears { get; init; } = 3;

    public int MinPeers { get; init; } = 15;

    public decimal QualityWeight { get; init; } = 1m;

    public decimal PriceWeight { get; init; } = 1m;

    public int FocusSize { get; init; } = 30;

    /// <summary>Companies of one sector allowed in the global list; 0 turns the cap off.</summary>
    public int MaxPerSectorGlobal { get; init; } = 5;

    public decimal DiscountRate { get; init; } = 0.09m;

    public int ValuationYears { get; init; } = 5;

    public decimal GrowthFloor { get; init; } = -0.05m;

    public decimal GrowthCap { get; init; } = 0.12m;

    public decimal ScenarioSpread { get; init; } = 0.05m;

    public decimal PessimisticFloor { get; init; } = -0.10m;

    public decimal ExitPeSectorCap { get; init; } = 1.5m;

    public int MinEpsYears { get; init; } = 3;

    public int MetricsRetentionRuns { get; init; } = 26;

    /// <summary>The parameters as one canonical line (fixed order, invariant culture, trailing zeros removed): what is hashed and what the run stores.</summary>
    public string Canonical() =>
        string.Join(';',
            "regions=" + string.Join(',', RankedRegions.Select(r => r.ToString()).Order(StringComparer.Ordinal)),
            N("minMarketCapEur", MinMarketCapEur), N("minYears", MinYears), N("maxPriceAgeDays", MaxPriceAgeDays), N("maxAccountsAgeMonths", MaxAccountsAgeMonths),
            N("fcfWindow", FcfWindow), N("fcfPositiveYears", FcfPositiveYears), N("maxNetDebtToEbitda", MaxNetDebtToEbitda), N("maxShareGrowth", MaxShareGrowth),
            N("shareGrowthYears", ShareGrowthYears), N("minPeers", MinPeers), N("qualityWeight", QualityWeight), N("priceWeight", PriceWeight),
            N("focusSize", FocusSize), N("maxPerSectorGlobal", MaxPerSectorGlobal), N("discountRate", DiscountRate), N("valuationYears", ValuationYears),
            N("growthFloor", GrowthFloor), N("growthCap", GrowthCap), N("scenarioSpread", ScenarioSpread), N("pessimisticFloor", PessimisticFloor),
            N("exitPeSectorCap", ExitPeSectorCap), N("minEpsYears", MinEpsYears));

    /// <summary>A hash of the parameters that change what a run computes. <c>MetricsRetentionRuns</c> only decides what is kept afterwards, so it is not part of it.</summary>
    public string Hash() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical())))[..16];

    private static string N(string name, decimal value) => name + "=" + value.ToString("0.############################", CultureInfo.InvariantCulture);
}
