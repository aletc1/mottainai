namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The median volatility of the stocks of one region that have stored history, and how many they are.</summary>
public sealed record RegionVolatility(decimal Median, int Peers);
