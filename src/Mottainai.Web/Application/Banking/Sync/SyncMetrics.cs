using System.Diagnostics;
using System.Diagnostics.Metrics;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// The metrics of synchronisation (meter <c>Mottainai.Sync</c>, registered in ServiceDefaults). Tags are technical values only (a trigger, a status, a reason code): no id of a family, a
/// connection or a bank, and never an amount or a text. S11 builds its dashboards and alerts on these and on <see cref="SyncAlerts"/>.
/// </summary>
public static class SyncMetrics
{
    public const string MeterName = "Mottainai.Sync";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Runs = Meter.CreateCounter<long>("sync.runs", description: "Runs that ended, by trigger and status");
    private static readonly Histogram<double> RunDuration = Meter.CreateHistogram<double>("sync.run.duration", unit: "s", description: "How long a run took");
    private static readonly Counter<long> Connections = Meter.CreateCounter<long>("sync.connections", description: "Connections by outcome (queued, skipped, succeeded, failed) and reason");
    private static readonly Counter<long> Transactions = Meter.CreateCounter<long>("sync.transactions", description: "Transactions a run stored or changed, by kind");
    private static readonly Counter<long> BudgetUsed = Meter.CreateCounter<long>("sync.budget.used", description: "Runs that called the bank without a person present, which is what the daily limit counts");
    private static readonly Counter<long> Windows = Meter.CreateCounter<long>("sync.windows", description: "Scheduled windows by status (planned, finished, failed)");

    public static void RunFinished(SyncTrigger trigger, SyncRunStatus status, string? code, TimeSpan duration, bool unattended, int created, int updated, int reconciled, int cancelled, int missing)
    {
        var tags = new TagList { { "trigger", trigger.ToString() }, { "status", status.ToString() } };
        Runs.Add(1, tags);
        RunDuration.Record(duration.TotalSeconds, new TagList { { "trigger", trigger.ToString() } });
        Connections.Add(1, new TagList { { "outcome", status == SyncRunStatus.Succeeded ? "succeeded" : "failed" }, { "reason", code ?? "none" } });
        if (unattended)
        {
            BudgetUsed.Add(1, new TagList { { "trigger", trigger.ToString() } });
        }

        AddTransactions("new", created);
        AddTransactions("updated", updated);
        AddTransactions("reconciled", reconciled);
        AddTransactions("cancelled", cancelled);
        AddTransactions("missing", missing);
    }

    /// <summary>A connection that got a run in a window, or the reason it did not.</summary>
    public static void ConnectionPlanned(string reason) =>
        Connections.Add(1, new TagList { { "outcome", reason == "queued" ? "queued" : "skipped" }, { "reason", reason } });

    public static void WindowPlanned() => Windows.Add(1, new TagList { { "status", "planned" } });

    public static void WindowClosed(bool failed) => Windows.Add(1, new TagList { { "status", failed ? "failed" : "finished" } });

    private static void AddTransactions(string kind, int count)
    {
        if (count > 0)
        {
            Transactions.Add(count, new TagList { { "kind", kind } });
        }
    }
}
