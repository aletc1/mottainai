using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The change-set lifecycle (docs/decisions/0013-change-sets.md), the contract the MCP server of S9 uses for every write: propose (a draft with its diff, nothing written to the movements),
/// apply (atomic, idempotent, only the movements still as they were when proposed), undo (only the movements still as the apply left them) and expiry of a draft after 15 minutes.
/// Writes go through tracked entities in chunks (no <c>ExecuteUpdate</c>, no raw SQL on tenant data) inside one database transaction.
/// </summary>
public sealed class ChangeSetService(IAppDbContext db, IClassificationSettings settings, TimeProvider clock)
{
    public const int Chunk = 1000;
    public const int MaxSkippedListed = 500;

    /// <summary>Stores a plan as a draft, or, with <paramref name="applyNow"/>, applies it at once (a single manual change, or what the system classified after a sync). A plan with nothing to change stores nothing.</summary>
    public async Task<Result<ChangeSetDto>> CreateAsync(ChangePlan plan, ChangeActor actor, bool applyNow, CancellationToken cancellationToken, Func<CancellationToken, Task>? inTransaction = null)
    {
        if (plan.Items.Count == 0)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, "nothing-to-change");
        }

        if (plan.Items.Count > settings.MaxItems(actor.Origin))
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, "change-set-too-large");
        }

        var now = clock.GetUtcNow();
        var set = new ChangeSet
        {
            Status = applyNow ? ChangeSetStatus.Applied : ChangeSetStatus.Draft,
            Origin = actor.Origin,
            Kind = plan.Kind,
            AuthorUserId = actor.UserId,
            RuleId = plan.RuleId,
            RuleVersion = plan.RuleVersion,
            SyncRunId = plan.SyncRunId,
            Summary = ChangeSetSummaries.Serialize(ChangeSetSummaries.Build(plan.Items)),
            ItemCount = plan.Items.Count,
            CreatedAt = now,
            ExpiresAt = applyNow ? null : now + settings.DraftLifetime,
            AppliedAt = applyNow ? now : null,
            AppliedByUserId = applyNow ? actor.UserId : null,
        };

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        db.ChangeSets.Add(set);
        db.AuditLog.Add(AuditEntries.Create(actor.UserId, applyNow ? "classification.change-set.applied" : "classification.change-set.proposed", now, nameof(ChangeSet), set.Id.ToString(), AuditDetails(set, actor)));
        await db.SaveChangesAsync(cancellationToken);

        foreach (var items in plan.Items.Chunk(Chunk))
        {
            db.ChangeSetItems.AddRange(items.Select(i => new ChangeSetItem
            {
                ChangeSetId = set.Id,
                TransactionId = i.TransactionId,
                Before = StateSnapshots.Serialize(i.Before),
                After = StateSnapshots.Serialize(i.After),
                Outcome = ItemOutcome.Pending,
            }));
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        if (applyNow)
        {
            var skipped = await WriteItemsAsync(set.Id, apply: true, now, cancellationToken);
            if (plan.Kind == ChangeSetKind.Merge && skipped.Count > 0)
            {
                // A movement changed after the plan was made: archiving the source now would leave it under an archived node, and a merge cannot be undone. Nothing is kept; try again.
                await transaction.RollbackAsync(cancellationToken);
                db.ChangeTracker.Clear();

                return Result.Fail<ChangeSetDto>(ErrorKind.Conflict, "changed-since-draft");
            }

            await RecordSkippedAsync(set.Id, skipped, cancellationToken);
        }

        // What must succeed or fail together with the change (a merge also moves a node's children and rules). The tracker was cleared: it loads what it needs again.
        if (inTransaction is not null)
        {
            await inTransaction(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return Result.Ok(ChangeSetMapper.ToDto(await db.ChangeSets.AsNoTracking().SingleAsync(c => c.Id == set.Id, cancellationToken)));
    }

    public async Task<Result<ChangeSetDto>> ApplyAsync(Guid id, ChangeActor actor, CancellationToken cancellationToken)
    {
        await ExpireStaleAsync(cancellationToken);
        var set = await db.ChangeSets.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (set is null)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.NotFound, "change-set-not-found");
        }

        // Applying twice is the same as applying once.
        if (set.Status == ChangeSetStatus.Applied)
        {
            return Result.Ok(ChangeSetMapper.ToDto(set));
        }

        if (set.Status != ChangeSetStatus.Draft)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Conflict, set.Status == ChangeSetStatus.Expired ? "change-set-expired" : "change-set-not-applicable");
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        // Claim first: of two concurrent applies the loser fails here, on the row version, before writing anything.
        set.Status = ChangeSetStatus.Applied;
        set.AppliedAt = now;
        set.AppliedByUserId = actor.UserId;
        set.ExpiresAt = null;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            var current = await db.ChangeSets.AsNoTracking().SingleAsync(c => c.Id == id, cancellationToken);

            return current.Status == ChangeSetStatus.Applied ? Result.Ok(ChangeSetMapper.ToDto(current)) : Result.Fail<ChangeSetDto>(ErrorKind.Conflict, "change-set-not-applicable");
        }

        db.ChangeTracker.Clear();
        var skipped = await WriteItemsAsync(id, apply: true, now, cancellationToken);
        await RecordSkippedAsync(id, skipped, cancellationToken);
        db.AuditLog.Add(AuditEntries.Create(actor.UserId, "classification.change-set.applied", now, nameof(ChangeSet), id.ToString(), new { origin = actor.Origin.ToString(), kind = set.Kind.ToString(), items = set.ItemCount, skipped = skipped.Count }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Ok(ChangeSetMapper.ToDto(await db.ChangeSets.AsNoTracking().SingleAsync(c => c.Id == id, cancellationToken)));
    }

    public async Task<Result<ChangeSetDto>> UndoAsync(Guid id, ChangeActor actor, CancellationToken cancellationToken)
    {
        var set = await db.ChangeSets.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (set is null)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.NotFound, "change-set-not-found");
        }

        if (set.Status == ChangeSetStatus.Undone)
        {
            return Result.Ok(ChangeSetMapper.ToDto(set));
        }

        // A merge also moves rules and archives a node, which a restore of the movements alone would not put back.
        if (set.Status != ChangeSetStatus.Applied || set.Kind == ChangeSetKind.Merge)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Conflict, set.Kind == ChangeSetKind.Merge ? "change-set-not-undoable" : "change-set-not-applied");
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        set.Status = ChangeSetStatus.Undone;
        set.UndoneAt = now;
        set.UndoneByUserId = actor.UserId;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            var current = await db.ChangeSets.AsNoTracking().SingleAsync(c => c.Id == id, cancellationToken);

            return current.Status == ChangeSetStatus.Undone ? Result.Ok(ChangeSetMapper.ToDto(current)) : Result.Fail<ChangeSetDto>(ErrorKind.Conflict, "change-set-not-applied");
        }

        db.ChangeTracker.Clear();
        var skipped = await WriteItemsAsync(id, apply: false, now, cancellationToken);
        await RecordSkippedAsync(id, skipped, cancellationToken);
        db.AuditLog.Add(AuditEntries.Create(actor.UserId, "classification.change-set.undone", now, nameof(ChangeSet), id.ToString(), new { origin = actor.Origin.ToString(), kind = set.Kind.ToString(), items = set.ItemCount, skipped = skipped.Count }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Ok(ChangeSetMapper.ToDto(await db.ChangeSets.AsNoTracking().SingleAsync(c => c.Id == id, cancellationToken)));
    }

    /// <summary>Drafts nobody applied in time become Expired. Run on every read and apply, so no scheduler is needed.</summary>
    public async Task ExpireStaleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var stale = await db.ChangeSets.Where(c => c.Status == ChangeSetStatus.Draft && c.ExpiresAt != null && c.ExpiresAt <= now).ToListAsync(cancellationToken);
        if (stale.Count == 0)
        {
            return;
        }

        foreach (var set in stale)
        {
            set.Status = ChangeSetStatus.Expired;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Writes the items still pending (applying) or applied (undoing), a chunk at a time. A movement is written only if its classification still equals what the change expects (the
    /// "before" when applying, the "after" when undoing); any other is skipped and reported, never overwritten.
    /// </summary>
    private async Task<List<SkippedItemDto>> WriteItemsAsync(Guid setId, bool apply, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var skipped = new List<SkippedItemDto>();
        var from = apply ? ItemOutcome.Pending : ItemOutcome.Applied;
        while (true)
        {
            // An item leaves this filter as soon as its outcome is saved, so the next chunk is simply the next ones.
            var items = await db.ChangeSetItems.Where(i => i.ChangeSetId == setId && i.Outcome == from).OrderBy(i => i.TransactionId).Take(Chunk).ToListAsync(cancellationToken);
            if (items.Count == 0)
            {
                break;
            }

            var ids = items.Select(i => i.TransactionId).ToList();
            var transactions = await db.Transactions.Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);
            var tags = (await db.TransactionTags.Where(tt => ids.Contains(tt.TransactionId)).ToListAsync(cancellationToken)).ToLookup(tt => tt.TransactionId);

            foreach (var item in items)
            {
                var transaction = transactions[item.TransactionId];
                var rows = tags[item.TransactionId].ToList();
                var expected = StateSnapshots.Deserialize(apply ? item.Before : item.After);
                var target = StateSnapshots.Deserialize(apply ? item.After : item.Before);
                if (!StateOf(transaction, rows).SameAs(expected))
                {
                    item.Outcome = apply ? ItemOutcome.Skipped : ItemOutcome.UndoSkipped;
                    skipped.Add(new SkippedItemDto(item.TransactionId, apply ? "changed-since-draft" : "changed-since-apply"));
                    continue;
                }

                Write(transaction, rows, target, apply ? setId : target.ChangeSetId, now);
                item.Outcome = apply ? ItemOutcome.Applied : ItemOutcome.Undone;
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        return skipped;
    }

    private async Task RecordSkippedAsync(Guid setId, List<SkippedItemDto> skipped, CancellationToken cancellationToken)
    {
        if (skipped.Count == 0)
        {
            return;
        }

        var set = await db.ChangeSets.SingleAsync(c => c.Id == setId, cancellationToken);
        set.Skipped = ChangeSetMapper.WriteSkipped([.. skipped.Take(MaxSkippedListed)]);
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    public static ClassificationState StateOf(Transaction transaction, IEnumerable<TransactionTag> tags) =>
        new(
            transaction.CategoryId,
            transaction.MovementType,
            transaction.ClassificationSource,
            transaction.RuleId,
            transaction.ManualLocked,
            [.. tags.Select(t => new TagState(t.TagId, t.Source, t.RuleId)).OrderBy(t => t.TagId)],
            transaction.ChangeSetId);

    private void Write(Transaction transaction, List<TransactionTag> current, ClassificationState target, Guid? changeSetId, DateTimeOffset now)
    {
        transaction.CategoryId = target.CategoryId;
        transaction.MovementType = target.MovementType;
        transaction.ClassificationSource = target.Source;
        transaction.RuleId = target.RuleId;
        transaction.ManualLocked = target.Locked;
        transaction.ChangeSetId = changeSetId;

        var wanted = target.Tags.ToDictionary(t => t.TagId);
        foreach (var row in current)
        {
            if (!wanted.TryGetValue(row.TagId, out var tag))
            {
                db.TransactionTags.Remove(row);
            }
            else if (row.Source != tag.Source || row.RuleId != tag.RuleId)
            {
                row.Source = tag.Source;
                row.RuleId = tag.RuleId;
                row.ChangeSetId = changeSetId;
            }
        }

        foreach (var tag in target.Tags.Where(t => current.All(c => c.TagId != t.TagId)))
        {
            db.TransactionTags.Add(new TransactionTag { TransactionId = transaction.Id, TagId = tag.TagId, Source = tag.Source, RuleId = tag.RuleId, ChangeSetId = changeSetId, CreatedAt = now });
        }
    }

    private static object AuditDetails(ChangeSet set, ChangeActor actor) => new { origin = actor.Origin.ToString(), kind = set.Kind.ToString(), items = set.ItemCount, rule = set.RuleId, syncRun = set.SyncRunId };
}
