using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The totals the dashboard (S10) and the MCP tools (S9) read: a node's total with the breakdown by its direct children, and its evolution by month or year. Every part is its own grouped query over
/// <see cref="TotalsQuery"/> (a handful per call), so each part's total is exact even when a movement carries several tags, and amounts are never added across currencies.
/// </summary>
public sealed class NodeTotals(IAppDbContext db, TenantToday tenantToday)
{
    public const int MaxBuckets = 600;

    private sealed record Part(Guid? NodeId, string Name, string Path, string Role, Func<IQueryable<AmountRow>, IQueryable<AmountRow>> Select);

    private sealed record Group(string Currency, int Year, int Month, decimal Total, int Count);

    private sealed record Plan(TreeIndex Tree, ITreeNode? Node, string Path, bool KeepTransfers, Part Whole, List<Part> Parts, bool Overlaps);

    public async Task<Result<NodeSummaryDto>> SummaryAsync(TotalsScope scope, CancellationToken cancellationToken)
    {
        if ((scope.From is { } from && scope.To is { } to && from > to) || (scope.JointOnly && scope.HolderUserId is not null))
        {
            return Result.Fail<NodeSummaryDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var plan = await PlanAsync(scope, cancellationToken);
        if (plan is null)
        {
            return Result.Fail<NodeSummaryDto>(ErrorKind.NotFound, "node-not-found");
        }

        var booked = TotalsQuery.Rows(db, TransactionStatus.Booked, scope.From, scope.To, scope.AccountId, scope.HolderUserId, plan.KeepTransfers, scope.JointOnly);
        var pending = TotalsQuery.Rows(db, TransactionStatus.Pending, scope.From, scope.To, scope.AccountId, scope.HolderUserId, plan.KeepTransfers, scope.JointOnly);

        var whole = await GroupAsync(plan.Whole.Select(booked), byMonth: false, cancellationToken);
        var breakdown = new List<BreakdownItemDto>();
        var partCount = 0;
        foreach (var part in plan.Parts)
        {
            var groups = await GroupAsync(part.Select(booked), byMonth: false, cancellationToken);
            partCount += groups.Sum(g => g.Count);
            breakdown.Add(new BreakdownItemDto(part.NodeId, part.Name, part.Path, part.Role, Totals(groups)));
        }

        var pendingGroups = await GroupAsync(plan.Whole.Select(pending), byMonth: false, cancellationToken);

        // Tag children share movements: when they add up to more rows than the node has, say so instead of letting the reader add them.
        var overlap = plan.Overlaps ? Math.Max(0, partCount - whole.Sum(g => g.Count)) : 0;

        return Result.Ok(new NodeSummaryDto(scope.Kind.ToString(), scope.NodeId, plan.Path, scope.From, scope.To, Totals(whole), breakdown, Totals(pendingGroups), overlap > 0, overlap));
    }

    public async Task<Result<NodeEvolutionDto>> EvolutionAsync(TotalsScope scope, bool yearly, bool withBreakdown, CancellationToken cancellationToken)
    {
        if ((scope.From is { } from && scope.To is { } to && from > to) || (scope.JointOnly && scope.HolderUserId is not null))
        {
            return Result.Fail<NodeEvolutionDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var plan = await PlanAsync(scope, cancellationToken);
        if (plan is null)
        {
            return Result.Fail<NodeEvolutionDto>(ErrorKind.NotFound, "node-not-found");
        }

        var today = await tenantToday.GetAsync(cancellationToken);
        var all = TotalsQuery.Rows(db, TransactionStatus.Booked, null, null, scope.AccountId, scope.HolderUserId, plan.KeepTransfers, scope.JointOnly);

        // The history covers [first booking, today]; a period outside it, or a range that cuts it, is flagged partial.
        var earliest = await all.MinAsync(r => (DateOnly?)r.BookingDate, cancellationToken);
        var first = scope.From ?? earliest;
        var last = scope.To ?? today;
        if (first is null)
        {
            return Result.Ok(new NodeEvolutionDto(scope.Kind.ToString(), scope.NodeId, plan.Path, yearly ? "year" : "month", [], plan.Overlaps));
        }

        var starts = BucketStarts(first.Value, last, yearly);
        if (starts.Count > MaxBuckets)
        {
            return Result.Fail<NodeEvolutionDto>(ErrorKind.Invalid, "range-too-long");
        }

        var rows = TotalsQuery.Rows(db, TransactionStatus.Booked, first, last, scope.AccountId, scope.HolderUserId, plan.KeepTransfers, scope.JointOnly);
        var whole = await GroupAsync(plan.Whole.Select(rows), byMonth: true, cancellationToken);
        var partGroups = new List<(Part Part, List<Group> Groups)>();
        if (withBreakdown)
        {
            foreach (var part in plan.Parts)
            {
                partGroups.Add((part, await GroupAsync(part.Select(rows), byMonth: true, cancellationToken)));
            }
        }

        var buckets = new List<EvolutionBucketDto>();
        foreach (var start in starts)
        {
            var end = yearly ? new DateOnly(start.Year, 12, 31) : start.AddMonths(1).AddDays(-1);
            bool InBucket(Group g) => yearly ? g.Year == start.Year : g.Year == start.Year && g.Month == start.Month;
            var partial = (earliest is { } e && start < e) || end > today || start < first || end > last;
            var items = partGroups.Select(p => new BreakdownItemDto(p.Part.NodeId, p.Part.Name, p.Part.Path, p.Part.Role, Totals(p.Groups.Where(InBucket)))).ToList();

            buckets.Add(new EvolutionBucketDto(yearly ? $"{start.Year:0000}" : $"{start.Year:0000}-{start.Month:00}", start, end, partial, Totals(whole.Where(InBucket)), items));
        }

        return Result.Ok(new NodeEvolutionDto(scope.Kind.ToString(), scope.NodeId, plan.Path, yearly ? "year" : "month", buckets, plan.Overlaps));
    }

    private async Task<Plan?> PlanAsync(TotalsScope scope, CancellationToken cancellationToken)
    {
        var tree = await TreeStore.LoadAsync(db, scope.Kind, cancellationToken);
        ITreeNode? node = null;
        if (scope.NodeId is { } id)
        {
            node = tree.Find(id);
            if (node is null)
            {
                return null;
            }
        }

        return scope.Kind == TreeKind.Category ? PlanCategories(tree, node) : PlanTags(tree, node);
    }

    private static Plan PlanCategories(TreeIndex tree, ITreeNode? node)
    {
        var path = node is null ? "" : tree.DisplayPath(node.Id);
        // Internal transfers are not spending or income; they only show when the node is itself a transfer category.
        var keep = node is Category { Kind: CategoryKind.Transfer };
        var subtree = node is null ? null : tree.SubtreeIds(node.Id);
        var whole = new Part(node?.Id, node?.Name ?? "", path, "Total", rows => subtree is null ? rows : rows.Where(r => r.CategoryId != null && subtree.Contains(r.CategoryId.Value)));

        var parts = new List<Part>();
        var children = tree.ChildrenOf(node?.Id).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (var child in children)
        {
            var ids = tree.SubtreeIds(child.Id);
            parts.Add(new Part(child.Id, child.Name, tree.DisplayPath(child.Id), "Child", rows => rows.Where(r => r.CategoryId != null && ids.Contains(r.CategoryId.Value))));
        }

        if (node is not null && children.Count > 0)
        {
            var self = node.Id;
            parts.Add(new Part(self, node.Name, path, "Self", rows => rows.Where(r => r.CategoryId == self)));
        }

        if (node is null)
        {
            parts.Add(new Part(null, "", "", "Uncategorised", rows => rows.Where(r => r.CategoryId == null)));
        }

        return new Plan(tree, node, path, keep, whole, parts, Overlaps: false);
    }

    private Plan PlanTags(TreeIndex tree, ITreeNode? node)
    {
        var path = node is null ? "" : tree.DisplayPath(node.Id);
        IReadOnlySet<Guid> wholeIds = node is null ? tree.Nodes.Select(n => n.Id).ToHashSet() : tree.SubtreeIds(node.Id);
        var whole = new Part(node?.Id, node?.Name ?? "", path, "Total", rows => TotalsQuery.Tagged(db, rows, wholeIds));

        var parts = new List<Part>();
        var children = tree.ChildrenOf(node?.Id).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (var child in children)
        {
            IReadOnlySet<Guid> ids = tree.SubtreeIds(child.Id);
            parts.Add(new Part(child.Id, child.Name, tree.DisplayPath(child.Id), "Child", rows => TotalsQuery.Tagged(db, rows, ids)));
        }

        if (node is not null && children.Count > 0)
        {
            IReadOnlySet<Guid> own = new HashSet<Guid> { node.Id };
            parts.Add(new Part(node.Id, node.Name, path, "Self", rows => TotalsQuery.Tagged(db, rows, own)));
        }

        return new Plan(tree, node, path, KeepTransfers: false, whole, parts, Overlaps: true);
    }

    private static async Task<List<Group>> GroupAsync(IQueryable<AmountRow> rows, bool byMonth, CancellationToken cancellationToken)
    {
        // Two shapes on purpose: a constant in a grouping key is not translatable.
        if (!byMonth)
        {
            var totals = await rows.GroupBy(r => r.Currency).Select(g => new { Currency = g.Key, Total = g.Sum(r => r.Amount), Count = g.Count() }).ToListAsync(cancellationToken);

            return [.. totals.Select(g => new Group(g.Currency.Code, 0, 0, g.Total, g.Count))];
        }

        var raw = await rows
            .GroupBy(r => new { r.Currency, r.BookingDate.Year, r.BookingDate.Month })
            .Select(g => new { g.Key.Currency, g.Key.Year, g.Key.Month, Total = g.Sum(r => r.Amount), Count = g.Count() })
            .ToListAsync(cancellationToken);

        return [.. raw.Select(g => new Group(g.Currency.Code, g.Year, g.Month, g.Total, g.Count))];
    }

    private static List<AmountTotalDto> Totals(IEnumerable<Group> groups) =>
        [.. groups.GroupBy(g => g.Currency).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new AmountTotalDto(g.Key, decimal.Round(g.Sum(x => x.Total), 2), g.Sum(x => x.Count)))];

    private static List<DateOnly> BucketStarts(DateOnly first, DateOnly last, bool yearly)
    {
        var starts = new List<DateOnly>();
        var cursor = yearly ? new DateOnly(first.Year, 1, 1) : new DateOnly(first.Year, first.Month, 1);
        while (cursor <= last)
        {
            starts.Add(cursor);
            cursor = yearly ? cursor.AddYears(1) : cursor.AddMonths(1);
            if (starts.Count > MaxBuckets)
            {
                break;
            }
        }

        return starts;
    }
}
