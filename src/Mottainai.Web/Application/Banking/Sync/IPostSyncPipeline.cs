namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// What runs on an account's transactions after a sync has stored them. S7 plugs in the movement type only; S8 adds the rules engine as one more <see cref="IPostSyncStep"/>. Every step must be
/// idempotent: the same ids can come again, and nothing a person decided may be overwritten.
/// </summary>
public interface IPostSyncPipeline
{
    /// <param name="accountId">The account whose transactions changed.</param>
    /// <param name="transactionIds">The booked transactions that are new, changed or the result of a reconciliation in this sync.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    Task RunAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, CancellationToken cancellationToken);
}
