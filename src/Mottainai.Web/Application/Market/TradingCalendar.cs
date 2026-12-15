namespace Mottainai.Web.Application.Market;

/// <summary>The trading hours of the home markets by market identifier code: what "Before you place an order" reads. Not the end-of-day calendar.</summary>
public sealed class TradingCalendar(IReadOnlyDictionary<string, TradingSession> sessions)
{
    public TradingSession? Session(string? mic) => mic is not null && sessions.TryGetValue(mic, out var session) ? session : null;
}
