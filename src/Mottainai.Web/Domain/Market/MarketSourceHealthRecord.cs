namespace Mottainai.Web.Domain.Market;

/// <summary>How a source is doing, as persisted by the refresh worker: codes and counts only.</summary>
public sealed class MarketSourceHealthRecord
{
    public required string Source { get; set; }

    public DateTimeOffset? LastSuccessAt { get; set; }

    public DateTimeOffset? LastFailureAt { get; set; }

    public string? LastErrorCode { get; set; }

    public int ConsecutiveFailures { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
