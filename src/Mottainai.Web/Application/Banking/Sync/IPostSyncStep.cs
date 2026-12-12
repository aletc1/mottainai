namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>One step of <see cref="IPostSyncPipeline"/>, run in the order the steps are registered, inside the account's tenant scope and on the account's own context.</summary>
public interface IPostSyncStep
{
    Task ApplyAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken);
}
