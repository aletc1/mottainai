namespace Mottainai.Web.Domain.Market;

/// <summary>
/// The outcome of the initial screen of one stock (INV-7b; global reference data: ADR 0017): how many of its nine criteria are met, not met, without data or not applicable, and the criteria themselves as JSON. It lives apart from
/// <see cref="MarketInstrumentCheck"/> on purpose: a criterion that is not met is a fact about the stock, not an alert, so it never counts as one and never hides a stock from the "no alerts" filters. Rewritten only when something changed.
/// </summary>
public sealed class MarketInstrumentScreen
{
    public Guid InstrumentId { get; set; }

    public int Met { get; set; }

    public int NotMet { get; set; }

    public int NoData { get; set; }

    public int NotApplicable { get; set; }

    /// <summary>JSON: each criterion with its outcome, reason, figures (thresholds included) and labels. No text is stored.</summary>
    public required string Detail { get; set; }

    public int ParamsVersion { get; set; }

    public DateTimeOffset AsOf { get; set; }

    public DateTimeOffset ComputedAt { get; set; }
}
