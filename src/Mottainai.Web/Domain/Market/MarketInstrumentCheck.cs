namespace Mottainai.Web.Domain.Market;

/// <summary>
/// The current outcome of one check for one stock (global reference data: ADR 0017). <c>Level</c> is <c>Ok</c>, <c>Warn</c>, <c>Alert</c>, <c>Info</c>, <c>NoData</c> or <c>NotApplicable</c>; <c>Detail</c> is JSON with the figures, labels (dates, sources, bases) and notes the
/// sentence is built from; no text is stored. <c>RunId</c> is the checks run that wrote it, null when an on-demand recompute did. Rewritten only when something changed.
/// </summary>
public sealed class MarketInstrumentCheck
{
    public Guid InstrumentId { get; set; }

    public required string CheckKey { get; set; }

    public required string Level { get; set; }

    public string? Reason { get; set; }

    public required string Detail { get; set; }

    public int ParamsVersion { get; set; }

    public Guid? RunId { get; set; }

    public DateTimeOffset AsOf { get; set; }

    public DateTimeOffset ComputedAt { get; set; }
}
