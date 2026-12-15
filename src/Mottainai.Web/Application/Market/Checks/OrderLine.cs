namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// One line of "Before you place an order": <c>market-closed</c> (the order waits for the opening), <c>market-break</c> (lunch break), <c>session-edge</c> (the first or last minutes of the session, a warning), <c>hours-unavailable</c> and <c>core-satellite</c> (a reminder).
/// Computed live from the clock and the market's hours, never stored. <c>Labels</c> carry the market, the time zone and the instants the sentence names.
/// </summary>
public sealed record OrderLine(string Key, CheckLevel Level, IReadOnlyDictionary<string, decimal> Figures, IReadOnlyDictionary<string, string> Labels);
