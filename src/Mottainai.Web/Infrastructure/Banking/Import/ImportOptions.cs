namespace Mottainai.Web.Infrastructure.Banking.Import;

/// <summary>Configuration section <c>Import</c>: how the in-process import worker behaves (docs/decisions/0007-import-execution-model.md).</summary>
public sealed class ImportOptions
{
    public const string SectionName = "Import";

    /// <summary>Turns the background worker off (tests that drive the processor by hand). The queue is the <c>sync_runs</c> table either way.</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>How often the worker looks for runs that are waiting or whose worker died, when nothing woke it.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>How long a worker owns a run without renewing it. A run whose lease passed has lost its worker and is resumed by whoever finds it.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromSeconds(90);

    public TimeSpan LeaseRenewal { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>A run taken this many times without ever finishing is failed instead of resumed again.</summary>
    public int MaxAttempts { get; set; } = 5;
}
