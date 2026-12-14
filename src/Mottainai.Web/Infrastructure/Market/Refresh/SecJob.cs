using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The nightly run of the SEC's official accounts (INV-5), always inside <c>Market:Sec:RunTimeBudget</c> and ending in seconds when nothing is due. Phases: the companies and their own records;
/// the facts (the bulk file on the first night and each quarter, the week's filers otherwise); the ties between stocks and companies and their classification by industry code; and the text of the
/// latest annual reports. A phase the SEC refuses (rate, agent, network) ends the run's use of it and the rest is for tomorrow. It is the only caller of the SEC: no request of a person ever is.
/// Counts and technical codes only in the logs.
/// </summary>
public sealed class SecJob(
    ISecFilingsSource source,
    SecUniversePhase universePhase,
    SecFactsPhase factsPhase,
    SecLinkPhase linkPhase,
    SecTextPhase textPhase,
    IOptions<MarketOptions> options,
    TimeProvider clock,
    ILogger<SecJob> logger) : IMarketRefreshJob
{
    private static readonly string[] Refusals = ["rate-limited", "unauthorised", "network", "timeout"];

    public MarketRunKind Kind => MarketRunKind.Sec;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        if (!source.IsConfigured)
        {
            // A person who pressed the button is told; the night is not made a failure every time until the contact is set.
            if (run.Trigger == MarketRunTrigger.Admin)
            {
                throw new MarketSourceException(MarketSources.Sec, "not-configured");
            }

            logger.SecNotConfigured(run.Id);

            return new JobResult(0, 0, 0, 0);
        }

        var deadline = clock.GetUtcNow() + options.Value.Sec.RunTimeBudget;
        var phases = new List<PhaseResult>();

        var universe = Report(run, "universe", await universePhase.RunAsync(deadline, cancellationToken), phases);
        var facts = IsRefusal(universe) ? PhaseResult.Empty : Report(run, "facts", await factsPhase.RunAsync(deadline, cancellationToken), phases);
        Report(run, "link", await linkPhase.RunAsync(deadline, cancellationToken), phases);
        Report(run, "classify", await linkPhase.ClassifyAsync(deadline, cancellationToken), phases);
        if (!IsRefusal(universe) && !IsRefusal(facts))
        {
            Report(run, "text", await textPhase.RunAsync(deadline, cancellationToken), phases);
        }

        var refused = phases.Select(p => p.StoppedBy).FirstOrDefault(c => c is not null && Refusals.Contains(c));
        if (refused is not null && phases.Sum(p => p.Ok) == 0)
        {
            throw new MarketSourceException(MarketSources.Sec, refused);
        }

        return new JobResult(facts.Total, facts.Ok, facts.Failed, Math.Max(0, facts.Total - facts.Ok - facts.Failed));
    }

    private static bool IsRefusal(PhaseResult result) => result.StoppedBy is not null && Refusals.Contains(result.StoppedBy);

    private PhaseResult Report(MarketRefreshRun run, string phase, PhaseResult result, List<PhaseResult> phases)
    {
        phases.Add(result);
        logger.SecPhase(run.Id, phase, result.Total, result.Ok, result.Failed);
        if (result.StoppedBy is { } code)
        {
            logger.SecStopped(run.Id, phase, code);
        }

        return result;
    }
}
