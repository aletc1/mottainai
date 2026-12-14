namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>A figure of one fiscal year (a missing one is null, never zero).</summary>
public sealed record MetricYear(int FiscalYear, decimal? Value);
