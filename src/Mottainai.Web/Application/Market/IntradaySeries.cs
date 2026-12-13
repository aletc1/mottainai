namespace Mottainai.Web.Application.Market;

public sealed record IntradaySeries(string Symbol, string? Currency, IReadOnlyList<IntradayBar> Bars);
