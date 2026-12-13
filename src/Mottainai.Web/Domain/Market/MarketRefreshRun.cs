namespace Mottainai.Web.Domain.Market;

/// <summary>One run of a market refresh (catalogue, end of day for a venue, crypto, FX, warm-up). The row is the lock: unique windows and one running run per kind and scope (docs/decisions/0009 pattern).</summary>
public sealed class MarketRefreshRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public MarketRunKind Kind { get; set; }

    public required string Scope { get; set; }

    public DateTimeOffset? WindowAt { get; set; }

    public MarketRunTrigger Trigger { get; set; }

    public MarketRunStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public DateTimeOffset? LeaseUntil { get; set; }

    public int Attempt { get; set; }

    public int Total { get; set; }

    public int Ok { get; set; }

    public int Failed { get; set; }

    public int Skipped { get; set; }

    public string? ErrorCode { get; set; }
}
