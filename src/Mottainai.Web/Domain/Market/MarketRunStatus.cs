namespace Mottainai.Web.Domain.Market;

/// <summary>The state of a market refresh run.</summary>
public enum MarketRunStatus
{
    Queued,
    Running,
    Succeeded,
    Failed,
}
