using System.Diagnostics;
using System.Diagnostics.Metrics;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The metrics of the market refresh (meter <c>Mottainai.Market</c>, registered in ServiceDefaults). Tags are technical values only: a kind, a status, a venue or source name, a code.</summary>
public static class MarketMetrics
{
    public const string MeterName = "Mottainai.Market";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Runs = Meter.CreateCounter<long>("market.runs", description: "Refresh runs that ended, by kind and status");
    private static readonly Histogram<double> RunDuration = Meter.CreateHistogram<double>("market.run.duration", unit: "s", description: "How long a refresh run took");
    private static readonly Counter<long> Instruments = Meter.CreateCounter<long>("market.instruments", description: "Instruments a run handled, by kind and outcome (ok, failed, skipped)");
    private static readonly Counter<long> OnDemand = Meter.CreateCounter<long>("market.ondemand", description: "On-demand loads, by what was loaded and the outcome");

    public static void RunFinished(MarketRunKind kind, MarketRunStatus status, TimeSpan duration, int ok, int failed, int skipped)
    {
        Runs.Add(1, new TagList { { "kind", kind.ToString() }, { "status", status.ToString() } });
        RunDuration.Record(duration.TotalSeconds, new TagList { { "kind", kind.ToString() } });
        Instruments.Add(ok, new TagList { { "kind", kind.ToString() }, { "outcome", "ok" } });
        Instruments.Add(failed, new TagList { { "kind", kind.ToString() }, { "outcome", "failed" } });
        Instruments.Add(skipped, new TagList { { "kind", kind.ToString() }, { "outcome", "skipped" } });
    }

    public static void Loaded(string what, string? code) => OnDemand.Add(1, new TagList { { "what", what }, { "outcome", code ?? "ok" } });
}
