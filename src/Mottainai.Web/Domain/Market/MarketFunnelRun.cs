namespace Mottainai.Web.Domain.Market;

/// <summary>
/// One run of the weekly screen, an immutable snapshot (global reference data: ADR 0017). It keeps the parameters it ran with (as JSON, a hash and a version that goes up when the hash changes), the as-of
/// of the stored fundamentals and prices per region, and the counts per stage and region. The application's role may insert but never update or delete it.
/// </summary>
public sealed class MarketFunnelRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>The refresh run that made it: unique, so a retry after a commit finds the snapshot already there.</summary>
    public Guid RefreshRunId { get; set; }

    public DateTimeOffset AsOf { get; set; }

    public Guid? PreviousRunId { get; set; }

    public required string ParamsHash { get; set; }

    public int ParamsVersion { get; set; }

    public required string Params { get; set; }

    public required string FundamentalsAsOf { get; set; }

    public required string PricesAsOf { get; set; }

    public required string Counts { get; set; }

    public int Evaluated { get; set; }

    public int Scored { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset FinishedAt { get; set; }

    public int DurationMs { get; set; }
}
