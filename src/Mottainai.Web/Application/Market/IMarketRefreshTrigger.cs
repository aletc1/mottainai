using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

public interface IMarketRefreshTrigger
{
    /// <summary>Queues one run for an administrator. <c>false</c> when a run of the same kind and scope is already queued or running.</summary>
    Task<bool> QueueAsync(MarketRunKind kind, string scope, CancellationToken cancellationToken, MarketRunTrigger trigger = MarketRunTrigger.Admin);
}
