namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The stored risk figures of a stock (total-return basis, up to ten years): what its price series has done.</summary>
public sealed record CheckRisk(DateOnly AsOfDate, decimal YearsOfHistory, decimal? Volatility, decimal? MaxDrawdown);
