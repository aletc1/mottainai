namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The numbers of the run's parameters that a sentence on the page quotes ("net debt over EBITDA above 3"), so the text follows the run it explains and never a number copied into the page.</summary>
public sealed record FunnelQuotedParametersDto(
    decimal MinMarketCapEur,
    int MinYears,
    int MaxPriceAgeDays,
    int MaxAccountsAgeMonths,
    int FcfWindow,
    int FcfPositiveYears,
    decimal MaxNetDebtToEbitda,
    decimal MaxShareGrowth,
    int ShareGrowthYears,
    int MinPeers,
    int FocusSize,
    int MaxPerSectorGlobal,
    decimal DiscountRate,
    int ValuationYears,
    int MinEpsYears);
