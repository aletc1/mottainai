using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>One kind of refresh run. A source that fails throws a <c>MarketSourceException</c>: the run ends Failed with its technical code.</summary>
public interface IMarketRefreshJob
{
    MarketRunKind Kind { get; }

    Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken);
}
