namespace Mottainai.Web.Hosting;

/// <summary>
/// Configuration section <c>RateLimits</c>: the per-address limits of the API (S11), per minute. The sign-in limits stay in <c>Auth</c>. They are in memory per replica, so with two replicas the
/// effective limit is up to twice these values.
/// </summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimits";

    /// <summary>Every unsafe request (POST, PUT, PATCH, DELETE) under <c>/api</c>: a ceiling against a runaway client, far above what a family does.</summary>
    public int ApiWritePerMinute { get; set; } = 120;

    /// <summary>Connecting, reconnecting, syncing and deleting bank connections, and creating or validating connectors and their keys: each touches the bank or Key Vault.</summary>
    public int BankOperationsPerMinute { get; set; } = 10;

    /// <summary>Applying and undoing change sets, applying rules, and classifying in bulk: each can rewrite thousands of rows.</summary>
    public int BulkChangesPerMinute { get; set; } = 20;

    /// <summary>The consent screen's approve and deny calls.</summary>
    public int ConsentPerMinute { get; set; } = 30;

    /// <summary>The session check (<c>/auth/me</c>) and the CSRF token (<c>/auth/csrf</c>) that every page load makes, apart from the stricter <c>/auth</c> limit.</summary>
    public int SessionChecksPerMinute { get; set; } = 600;

    /// <summary>The anonymous health endpoint, which runs the database check.</summary>
    public int HealthPerMinute { get; set; } = 60;
}
