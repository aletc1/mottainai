namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// What runs on an account's transactions after a sync has stored them. S7 plugs in the movement type; S8 adds the rules engine (<c>ClassificationStep</c>) as one more <see cref="IPostSyncStep"/>. Every step must be
/// idempotent: the same ids can come again, and nothing a person decided may be overwritten.
/// </summary>
public interface IPostSyncPipeline
{
    /// <param name="accountId">The account whose transactions changed.</param>
    /// <param name="transactionIds">The booked transactions that are new, changed or the result of a reconciliation in this sync.</param>
    /// <param name="syncRunId">The sync run, for the provenance of what the steps change (null when a step is run outside a run).</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    Task RunAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken);
}
