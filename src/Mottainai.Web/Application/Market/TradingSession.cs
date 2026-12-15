namespace Mottainai.Web.Application.Market;

/// <summary>The trading hours of a market, in its own zone, for "Before you place an order": when it opens and closes on a weekday, and the lunch break where it has one. Not the end-of-day calendar (<see cref="ExchangeSchedule"/>): a market with hours here has no end-of-day window because of it.</summary>
public sealed record TradingSession(TimeZoneInfo Zone, TimeOnly Open, TimeOnly Close, TimeOnly? BreakStart = null, TimeOnly? BreakEnd = null);
