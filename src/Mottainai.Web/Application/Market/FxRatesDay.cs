namespace Mottainai.Web.Application.Market;

/// <summary>ECB reference rates of one day: units of each currency per 1 EUR.</summary>
public sealed record FxRatesDay(DateOnly Date, IReadOnlyDictionary<string, decimal> PerEur);
