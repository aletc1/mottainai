namespace Mottainai.Web.Application.Market;

public sealed record DailyHistory(string Symbol, string? Currency, string? Exchange, IReadOnlyList<DailyBar> Bars, IReadOnlyList<DividendEvent> Dividends);
