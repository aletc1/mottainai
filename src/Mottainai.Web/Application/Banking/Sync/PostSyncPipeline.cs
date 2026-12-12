namespace Mottainai.Web.Application.Banking.Sync;

public sealed class PostSyncPipeline(IEnumerable<IPostSyncStep> steps) : IPostSyncPipeline
{
    public async Task RunAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken)
    {
        foreach (var step in steps)
        {
            await step.ApplyAsync(accountId, transactionIds, syncRunId, cancellationToken);
        }
    }
}
