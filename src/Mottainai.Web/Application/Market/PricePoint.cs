namespace Mottainai.Web.Application.Market;

/// <summary>One value of a daily series: the close, or the dividend-adjusted close, depending on the basis the caller picked.</summary>
public sealed record PricePoint(DateOnly Date, decimal Value);
