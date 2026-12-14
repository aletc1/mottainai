namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>One figure the screen used, with where it came from: the fiscal year, the currency, the source and when it was fetched, and how it was obtained when it is not the figure as reported (<c>derived</c>, <c>net-income-per-share</c>…).</summary>
public sealed record MetricFigure(decimal? Value, int? FiscalYear, string? Currency, string? Source, DateTimeOffset? FetchedAt, string? Basis);
