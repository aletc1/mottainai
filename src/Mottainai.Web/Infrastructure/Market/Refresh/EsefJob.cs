using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The nightly run of the European register of annual reports (INV-5 part B), always inside <c>Market:Esef:RunTimeBudget</c>. Phases: the index (companies and reports added since the last night); the
/// ties between stocks and companies by LEI; the reports, one at a time, the biggest linked companies first. A phase the register refuses ends the run's use of it and the rest is for tomorrow. It is the only
/// caller of the register: no request of a person ever is. Counts and technical codes only in the logs.
/// </summary>
public sealed class EsefJob(EsefIndexPhase indexPhase, EsefLinkPhase linkPhase, EsefReportsPhase reportsPhase, IOptions<MarketOptions> options, TimeProvider clock, ILogger<EsefJob> logger) : IMarketRefreshJob
{
    private static readonly string[] Refusals = ["rate-limited", "unauthorised", "network", "timeout", "source-unavailable"];

    public MarketRunKind Kind => MarketRunKind.Esef;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        var deadline = clock.GetUtcNow() + options.Value.Esef.RunTimeBudget;
        var phases = new List<PhaseResult>();
        var index = Report(run, "index", await indexPhase.RunAsync(deadline, cancellationToken), phases);
        Report(run, "link", await linkPhase.RunAsync(cancellationToken), phases);
        var reports = Report(run, "reports", await reportsPhase.RunAsync(deadline, cancellationToken), phases);

        var refused = phases.Select(p => p.StoppedBy).FirstOrDefault(c => c is not null && Refusals.Contains(c));
        if (refused is not null && phases.Sum(p => p.Ok) == 0)
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, refused);
        }

        return new JobResult(reports.Total + index.Ok, reports.Ok + index.Ok, reports.Failed, Math.Max(0, reports.Total - reports.Ok - reports.Failed));
    }

    private PhaseResult Report(MarketRefreshRun run, string phase, PhaseResult result, List<PhaseResult> phases)
    {
        phases.Add(result);
        logger.EsefPhase(run.Id, phase, result.Total, result.Ok, result.Failed);
        if (result.StoppedBy is { } code)
        {
            logger.EsefStopped(run.Id, phase, code);
        }

        return result;
    }
}
