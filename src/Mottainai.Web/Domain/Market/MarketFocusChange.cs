namespace Mottainai.Web.Domain.Market;

/// <summary>
/// A company's move in a list between two runs (global reference data: ADR 0017), stored for the global list and each region's: <c>Entered</c>, <c>Exited</c> or <c>Moved</c>, the ranks, the stage it stopped at and
/// the reason (<c>Score</c>, <c>Filter</c>, <c>Data</c> or <c>Params</c>) with its detail (the rule). The other lists' movements are computed from two runs when asked.
/// </summary>
public sealed class MarketFocusChange
{
    public Guid RunId { get; set; }

    public required string Scope { get; set; }

    public Guid InstrumentId { get; set; }

    public required string Change { get; set; }

    public int? PreviousRank { get; set; }

    public int? NewRank { get; set; }

    public int? NewStage { get; set; }

    public required string Reason { get; set; }

    public string? ReasonDetail { get; set; }
}
