namespace Mottainai.Web.Domain.Market;

/// <summary>
/// One run of the warning checks (global reference data: ADR 0017), written once when it finishes: the weekly run it read, the parameters it used (as JSON, a hash and a version that rises when the hash changes), the risk-free reference
/// it used, the counts per check, level and region, and the timing. The application's role may insert but never update or delete it.
/// </summary>
public sealed class MarketCheckRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>The refresh run that made it: unique, so a retry after a commit finds the row already there.</summary>
    public Guid RefreshRunId { get; set; }

    /// <summary>The weekly funnel run whose valuations and quality percentiles were read; null when there was none yet.</summary>
    public Guid? FunnelRunId { get; set; }

    public DateTimeOffset AsOf { get; set; }

    public required string ParamsHash { get; set; }

    public int ParamsVersion { get; set; }

    public required string Params { get; set; }

    public Guid? ReferenceRateId { get; set; }

    public decimal? ReferenceRate { get; set; }

    public string? ReferenceLabel { get; set; }

    public DateOnly? ReferenceAsOf { get; set; }

    /// <summary>JSON: per region and check key, how many stocks are at each level.</summary>
    public required string Counts { get; set; }

    public int Evaluated { get; set; }

    public int Changed { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset FinishedAt { get; set; }

    public int DurationMs { get; set; }
}
