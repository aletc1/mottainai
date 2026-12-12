using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Computes what a change would do to the movements, never writing. Rules are applied with the full engine (precedence of docs/decisions/0012-classification-precedence.md): applying one rule
/// looks at the movements it matches and the ones it classified before, so a movement it no longer matches falls back to the next rule, the MCC map or nothing.
/// </summary>
public sealed class ChangePlanner(IAppDbContext db, ClassificationLoader loader, TransactionScanner scanner)
{
    /// <summary>One rule, as saved or as a candidate: <paramref name="candidate"/> is the version to evaluate (null when the rule is disabled or would be), <paramref name="existingRuleId"/> the rule it replaces.</summary>
    public async Task<ChangePlan> PlanRuleAsync(CompiledRule? candidate, Guid? existingRuleId, int? version, CancellationToken cancellationToken)
    {
        var runtime = await loader.LoadAsync(cancellationToken);
        var rules = runtime.Rules.Where(r => r.Id != existingRuleId).ToList();
        if (candidate is not null)
        {
            rules.Add(candidate);
            rules.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Id.CompareTo(b.Id));
        }

        var plan = new ChangePlan(ChangeSetKind.RuleApply, runtime) { RuleId = existingRuleId, RuleVersion = version };
        await foreach (var chunk in scanner.ScanAsync(TransactionScanner.Classifiable(db.Transactions), cancellationToken))
        {
            plan.Scanned += chunk.Count;
            foreach (var row in chunk)
            {
                var matches = candidate is not null && candidate.Matches(row.Input, runtime.Context);
                if (matches)
                {
                    plan.Matched++;
                    plan.LockedMatched += row.State.Locked || row.State.Source == ClassificationSource.Manual ? 1 : 0;
                    var (count, total) = plan.MatchedByCurrency.GetValueOrDefault(row.Input.Currency);
                    plan.MatchedByCurrency[row.Input.Currency] = (count + 1, total + row.Input.Amount);
                }

                var producedByTheRule = existingRuleId is { } id && (row.State.RuleId == id || row.State.Tags.Any(t => t.RuleId == id));
                if (matches || producedByTheRule)
                {
                    Evaluate(plan, row, rules, runtime.Context);
                }
            }
        }

        return plan;
    }

    /// <summary>Every enabled rule, the MCC map and the sign, over all the movements: a person's choices stay.</summary>
    public async Task<ChangePlan> PlanAllAsync(CancellationToken cancellationToken)
    {
        var runtime = await loader.LoadAsync(cancellationToken);
        var plan = new ChangePlan(ChangeSetKind.RulesApplyAll, runtime);
        await foreach (var chunk in scanner.ScanAsync(TransactionScanner.Classifiable(db.Transactions), cancellationToken))
        {
            plan.Scanned += chunk.Count;
            foreach (var row in chunk)
            {
                Evaluate(plan, row, runtime.Rules, runtime.Context);
            }
        }

        return plan;
    }

    /// <summary>The movements of one account that a sync brought and nothing has classified yet (no source): what the post-sync hook decides. A rule's or a person's choice is never revisited.</summary>
    public async Task<ChangePlan> PlanPostSyncAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken)
    {
        var runtime = await loader.LoadAsync(cancellationToken);
        var plan = new ChangePlan(ChangeSetKind.PostSync, runtime) { SyncRunId = syncRunId };
        foreach (var ids in transactionIds.Chunk(TransactionScanner.ChunkSize))
        {
            var source = TransactionScanner.Classifiable(db.Transactions.Where(t => t.BankAccountId == accountId && ids.Contains(t.Id)));
            await foreach (var chunk in scanner.ScanAsync(source, cancellationToken))
            {
                foreach (var row in chunk.Where(r => !r.State.Locked && r.State.Source is null or ClassificationSource.Mcc))
                {
                    plan.Scanned++;
                    Evaluate(plan, row, runtime.Rules, runtime.Context);
                }
            }
        }

        return plan;
    }

    /// <summary>A person's decision applied to the selected movements (<paramref name="selection"/> is already filtered and scoped to the family).</summary>
    public async Task<ChangePlan> PlanManualAsync(IQueryable<Domain.Entities.Transaction> selection, ManualChange change, ChangeSetKind kind, CancellationToken cancellationToken)
    {
        var runtime = await loader.LoadAsync(cancellationToken);
        var plan = new ChangePlan(kind, runtime);
        await foreach (var chunk in scanner.ScanAsync(TransactionScanner.Classifiable(selection), cancellationToken))
        {
            plan.Scanned += chunk.Count;
            foreach (var row in chunk)
            {
                var after = Decide(row, change, runtime);
                if (!after.SameAs(row.State))
                {
                    plan.Items.Add(new PlannedChange(row.Input.Id, row.State, after, row.Input.Amount, row.Input.Currency, row.Input.BookingDate));
                }
            }
        }

        return plan;
    }

    /// <summary>Moves what hangs on a category (its movements) or a tag (its tags on movements) to another node. Every status is included: a movement a booked one replaced keeps its link to the merged node otherwise.</summary>
    public async Task<ChangePlan> PlanMergeAsync(TreeKind kind, Guid sourceId, Guid targetId, CancellationToken cancellationToken)
    {
        var runtime = await loader.LoadAsync(cancellationToken);
        var plan = new ChangePlan(ChangeSetKind.Merge, runtime);
        var kinds = runtime.Context.CategoryKinds;
        var kindsDiffer = kind == TreeKind.Category && kinds.TryGetValue(sourceId, out var sourceKind) && kinds.TryGetValue(targetId, out var targetKind) && sourceKind != targetKind;
        var source = kind == TreeKind.Category
            ? db.Transactions.Where(t => t.CategoryId == sourceId)
            : db.Transactions.Where(t => db.TransactionTags.Any(tt => tt.TransactionId == t.Id && tt.TagId == sourceId));

        await foreach (var chunk in scanner.ScanAsync(source, cancellationToken))
        {
            plan.Scanned += chunk.Count;
            foreach (var row in chunk)
            {
                ClassificationState after;
                if (kind == TreeKind.Category)
                {
                    after = row.State with { CategoryId = targetId };
                    // A transfer, saving or refund category implies its movement type: moving into or out of one must not leave the type of the other. A type that is not the one the source
                    // category implied (a person or a rule chose it) stays.
                    if (kindsDiffer && row.State.MovementType == ClassificationEngine.DeriveMovementType(row.Input, sourceId, runtime.Context))
                    {
                        after = after with { MovementType = ClassificationEngine.DeriveMovementType(row.Input, targetId, runtime.Context) };
                    }
                }
                else
                {
                    var carried = row.State.Tags.First(t => t.TagId == sourceId);
                    var tags = row.State.Tags.Where(t => t.TagId != sourceId).ToList();
                    if (tags.All(t => t.TagId != targetId))
                    {
                        tags.Add(carried with { TagId = targetId });
                    }

                    after = row.State with { Tags = [.. tags.OrderBy(t => t.TagId)] };
                }

                plan.Items.Add(new PlannedChange(row.Input.Id, row.State, after, row.Input.Amount, row.Input.Currency, row.Input.BookingDate));
            }
        }

        return plan;
    }

    private static void Evaluate(ChangePlan plan, ScanRow row, IReadOnlyList<CompiledRule> rules, ClassificationContext context)
    {
        var after = ClassificationEngine.Evaluate(row.Input, row.State, rules, context);
        if (!after.SameAs(row.State))
        {
            plan.Items.Add(new PlannedChange(row.Input.Id, row.State, after, row.Input.Amount, row.Input.Currency, row.Input.BookingDate));
        }
    }

    private static ClassificationState Decide(ScanRow row, ManualChange change, ClassificationRuntime runtime)
    {
        var state = row.State;
        if (change.ResetToAutomatic)
        {
            // Clearing the lock forgets the person's category and type, and the rules, the MCC map and the sign decide again.
            var wasManual = state.Locked || state.Source == ClassificationSource.Manual;
            var cleared = wasManual ? state with { CategoryId = null, Source = null, RuleId = null, Locked = false } : state with { Locked = false };
            state = ClassificationEngine.Evaluate(row.Input, cleared, runtime.Rules, runtime.Context);
        }

        if (change.CategoryId is { } category)
        {
            state = state with
            {
                CategoryId = category,
                Source = ClassificationSource.Manual,
                RuleId = null,
                Locked = true,
                MovementType = change.MovementType ?? ClassificationEngine.DeriveMovementType(row.Input, category, runtime.Context),
            };
        }
        else if (change.MovementType is { } type)
        {
            state = state with { MovementType = type, Locked = true };
        }

        if (change.AddTags.Count > 0 || change.RemoveTags.Count > 0)
        {
            var tags = state.Tags.Where(t => !change.RemoveTags.Contains(t.TagId) && !change.AddTags.Contains(t.TagId)).ToList();
            tags.AddRange(change.AddTags.Where(id => !change.RemoveTags.Contains(id)).Select(id => new TagState(id, TagSource.Manual, null)));
            state = state with { Tags = [.. tags.OrderBy(t => t.TagId)] };
        }

        return state;
    }
}
