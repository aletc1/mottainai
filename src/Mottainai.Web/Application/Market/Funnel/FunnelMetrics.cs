namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The inputs of one company's evaluation, kept with the run so a rank can be explained later (<c>funnel_metrics</c>, kept for the last runs). <c>Figures</c> are keyed by name; the year series are
/// the ones a rule read (the free cash flow of each year of the window, the share counts compared).
/// </summary>
public sealed record FunnelMetrics(
    IReadOnlyDictionary<string, MetricFigure> Figures,
    IReadOnlyList<MetricYear> FcfByYear,
    string? FcfRule,
    decimal? MarketCap,
    string? MarketCapCurrency,
    DateTimeOffset? MarketCapAt,
    decimal? Price,
    string? PriceCurrency,
    DateTimeOffset? PriceAt,
    string AccountsCurrency);
