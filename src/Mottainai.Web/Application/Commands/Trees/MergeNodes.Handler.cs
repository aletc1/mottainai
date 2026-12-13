using System.Text.Json.Nodes;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class MergeNodesHandler(IAppDbContext db, ChangePlanner planner, ChangeSetService changes, ICurrentUser current, TimeProvider clock) : IRequestHandler<MergeNodes, ValueTask<Result<MergeResultDto>>>
{
    public async ValueTask<Result<MergeResultDto>> Handle(MergeNodes request, CancellationToken cancellationToken)
    {
        if (request.SourceId == request.TargetId)
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Invalid, "same-node");
        }

        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        var (source, target) = (index.Find(request.SourceId), index.Find(request.TargetId));
        if (source is null || target is null)
        {
            return Result.Fail<MergeResultDto>(ErrorKind.NotFound, "node-not-found");
        }

        if (TreeStore.IsProtected(source))
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Conflict, "node-protected");
        }

        if (!target.IsActive)
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Conflict, "parent-archived");
        }

        if (index.IsSelfOrDescendant(target.Id, source.Id))
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Invalid, "cycle");
        }

        var children = index.ChildrenOf(source.Id).ToList();
        if (children.Any(c => index.ChildNamed(target.Id, c.Name) is not null))
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Conflict, "duplicate-name");
        }

        if (children.Count > 0 && children.Max(c => index.Subtree(c.Id).Max(TreeIndex.Depth) - TreeIndex.Depth(c)) + TreeIndex.Depth(target) + 1 > TreeRules.MaxDepth)
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Invalid, "max-depth");
        }

        var childIds = children.Select(c => c.Id).ToList();
        var rulesUpdated = 0;
        var cardRows = 0;
        var actor = new ChangeActor(current.UserId, request.Origin);

        async Task MutateAsync(CancellationToken ct)
        {
            // The tracker was cleared by the change set: load again, then move the children, repoint the rules and archive the source.
            var fresh = await TreeStore.LoadAsync(db, request.Kind, ct);
            var freshTarget = fresh.Find(request.TargetId)!;
            foreach (var childId in childIds)
            {
                TreeMutations.Reparent(fresh, fresh.Find(childId)!, freshTarget);
            }

            fresh.Find(request.SourceId)!.IsActive = false;
            rulesUpdated = await RepointRulesAsync(request, ct);
            cardRows = await RepointCardRowsAsync(request, ct);
            db.AuditLog.Add(AuditEntries.Create(current.UserId, "tree.node.merged", clock.GetUtcNow(), request.Kind.ToString(), request.SourceId.ToString(), new { origin = request.Origin.ToString(), target = request.TargetId, children = childIds.Count, rules = rulesUpdated, cardRows }));
            await db.SaveChangesAsync(ct);
        }

        var plan = await planner.PlanMergeAsync(request.Kind, source.Id, target.Id, cancellationToken);
        try
        {
            if (plan.Items.Count == 0)
            {
                await using var transaction = await db.BeginTransactionAsync(cancellationToken);
                await MutateAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return Result.Ok(new MergeResultDto(null, 0, childIds.Count, rulesUpdated));
            }

            var created = await changes.CreateAsync(plan, actor, applyNow: true, cancellationToken, MutateAsync);

            return created.IsSuccess ? Result.Ok(new MergeResultDto(created.Value!.Id, plan.Items.Count, childIds.Count, rulesUpdated)) : Result.Fail<MergeResultDto>(created.Kind, created.Code!);
        }
        catch (DbUpdateException)
        {
            return Result.Fail<MergeResultDto>(ErrorKind.Conflict, "duplicate-name");
        }
    }

    /// <summary>Dashboard card rows that filtered by the merged node now filter by the target, so a card keeps adding up the same movements.</summary>
    private async Task<int> RepointCardRowsAsync(MergeNodes request, CancellationToken cancellationToken)
    {
        var rows = request.Kind == TreeKind.Category
            ? await db.DashboardCardRows.Where(r => r.CategoryId == request.SourceId).ToListAsync(cancellationToken)
            : await db.DashboardCardRows.Where(r => r.TagId == request.SourceId).ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            if (request.Kind == TreeKind.Category)
            {
                row.CategoryId = request.TargetId;
            }
            else
            {
                row.TagId = request.TargetId;
            }
        }

        return rows.Count;
    }

    /// <summary>Rules that set the merged category or add the merged tag now name the target. Each changed rule is a new version.</summary>
    private async Task<int> RepointRulesAsync(MergeNodes request, CancellationToken cancellationToken)
    {
        var source = request.SourceId.ToString();
        var target = request.TargetId.ToString();
        var now = clock.GetUtcNow();
        var updated = 0;
        // jsonb has no LIKE, and a family has a few dozen rules: the filter is made here.
        foreach (var rule in (await db.ClassificationRules.ToListAsync(cancellationToken)).Where(r => r.Actions.Contains(source, StringComparison.OrdinalIgnoreCase)))
        {
            if (JsonNode.Parse(rule.Actions) is not JsonObject actions)
            {
                continue;
            }

            var changed = false;
            if (request.Kind == TreeKind.Category && actions["setCategory"]?.ToString() == source)
            {
                actions["setCategory"] = target;
                changed = true;
            }
            else if (request.Kind == TreeKind.Tag && actions["addTags"] is JsonArray tags && tags.Any(t => t?.ToString() == source))
            {
                actions["addTags"] = new JsonArray([.. tags.Select(t => t?.ToString() == source ? target : t?.ToString()).Distinct().Select(id => (JsonNode?)JsonValue.Create(id))]);
                changed = true;
            }

            if (!changed)
            {
                continue;
            }

            rule.Actions = actions.ToJsonString();
            rule.Version++;
            rule.UpdatedByUserId = current.UserId;
            db.ClassificationRuleVersions.Add(new ClassificationRuleVersion
            {
                RuleId = rule.Id, Version = rule.Version, Name = rule.Name, Priority = rule.Priority, IsActive = rule.IsActive, Conditions = rule.Conditions, Actions = rule.Actions, CreatedByUserId = current.UserId, CreatedAt = now,
            });
            updated++;
        }

        return updated;
    }
}
