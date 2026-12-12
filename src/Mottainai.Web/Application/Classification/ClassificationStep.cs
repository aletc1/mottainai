using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The rules engine in the post-sync hook (docs/sync.md): classifies the movements a sync brought that nobody has classified yet (no source, or only the MCC map), never a person's or a
/// rule's earlier choice. What it changes is recorded as one System change set for the run and account, applied at once, so every classification has its provenance. It runs on its own
/// context: the import's tracked entities are not its to clear. Idempotent: the same ids again change nothing and record nothing.
/// </summary>
public sealed class ClassificationStep(IServiceScopeFactory scopes) : IPostSyncStep
{
    public async Task ApplyAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken)
    {
        if (transactionIds.Count == 0)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var plan = await scope.ServiceProvider.GetRequiredService<ChangePlanner>().PlanPostSyncAsync(accountId, transactionIds, syncRunId, cancellationToken);
        if (plan.Items.Count == 0)
        {
            return;
        }

        await scope.ServiceProvider.GetRequiredService<ChangeSetService>().CreateAsync(plan, new ChangeActor(null, ChangeOrigin.System), applyNow: true, cancellationToken);
    }
}
