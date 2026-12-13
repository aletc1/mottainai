using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// A handful of grouped queries (the period, the same days last year, the months around it, the pending ones, how far back the history goes) and the rest in memory over the category tree. The metric
/// rules are in docs/dashboard.md; the cash-flow classification is <see cref="CashflowTree"/>.
/// </summary>
public sealed class GetDashboardOverviewHandler(IAppDbContext db, TenantToday tenantToday) : IRequestHandler<GetDashboardOverview, ValueTask<Result<DashboardOverviewDto>>>
{
    private const int SeriesMonths = 12;
    private const int TopCount = 8;

    public async ValueTask<Result<DashboardOverviewDto>> Handle(GetDashboardOverview request, CancellationToken cancellationToken)
    {
        var scope = request.Scope;
        var today = await tenantToday.GetAsync(cancellationToken);
        if (DashboardPeriods.Resolve(scope, today) is not var (from, to))
        {
            return Result.Fail<DashboardOverviewDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var inProgress = from <= today && today <= to;
        var tree = new CashflowTree(await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken));
        var historyStart = await CashflowQueries.HistoryStartAsync(db, scope, cancellationToken);

        var periodGroups = await CashflowQueries.ByCategoryAsync(CashflowQueries.Rows(db, TransactionStatus.Booked, from, to, scope), cancellationToken);

        // Same calendar days a year earlier; while the period is running only up to today's date, so a half month is not set against a whole one.
        var compareFrom = from.AddYears(-1);
        var compareTo = (inProgress ? today : to).AddYears(-1);
        var lastYearGroups = historyStart is { } start && start <= compareTo
            ? await CashflowQueries.ByCategoryAsync(CashflowQueries.Rows(db, TransactionStatus.Booked, compareFrom, compareTo, scope), cancellationToken)
            : null;
        var comparisonPartial = historyStart is { } first && first > compareFrom;

        // The twelve months the chart shows end with the period (or today, while it runs); the average looks at the twelve full months before it. One query serves both.
        var effectiveTo = DateOnly.FromDayNumber(Math.Max(Math.Min(to.DayNumber, today.DayNumber), from.DayNumber));
        var seriesEnd = new DateOnly(effectiveTo.Year, effectiveTo.Month, 1);
        var fromMonth = new DateOnly(from.Year, from.Month, 1);
        var monthsFrom = seriesEnd.AddMonths(1 - SeriesMonths) < fromMonth.AddMonths(-12) ? seriesEnd.AddMonths(1 - SeriesMonths) : fromMonth.AddMonths(-12);
        var monthGroups = await CashflowQueries.ByMonthAsync(CashflowQueries.Rows(db, TransactionStatus.Booked, monthsFrom, effectiveTo, scope), cancellationToken);
        var pending = await CashflowQueries.PendingAsync(db, from, to, scope, cancellationToken);

        // A month counts towards the average only when the history covers all of it.
        var averageMonths = Enumerable.Range(1, 12).Select(k => fromMonth.AddMonths(-k)).Where(m => historyStart is { } hs && m >= hs).ToList();
        var months = DashboardPeriods.MonthsIn(from, to);

        var currencies = periodGroups.Select(g => g.Currency)
            .Concat(lastYearGroups?.Select(g => g.Currency) ?? [])
            .Concat(monthGroups.Select(g => g.Currency))
            .Concat(pending.Keys)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        var byMonth = monthGroups.ToLookup(g => (g.Currency, g.Year, g.Month));
        var result = new List<CurrencyOverviewDto>();
        foreach (var currency in currencies)
        {
            var periodCurrency = periodGroups.Where(g => g.Currency == currency).ToList();
            var current = new Cashflow();
            var nature = new NatureSpending();
            foreach (var group in periodCurrency)
            {
                current.Add(tree, group);
                nature.Add(tree, group);
            }

            ComparisonDto? comparison = null;
            if (lastYearGroups is not null)
            {
                var previous = new Cashflow();
                foreach (var group in lastYearGroups.Where(g => g.Currency == currency))
                {
                    previous.Add(tree, group);
                }

                comparison = new ComparisonDto(compareFrom, compareTo, comparisonPartial, previous.ToDto());
            }

            var series = new List<SeriesPointDto>();
            for (var i = 1 - SeriesMonths; i <= 0; i++)
            {
                var month = seriesEnd.AddMonths(i);
                var flow = new Cashflow();
                foreach (var group in byMonth[(currency, month.Year, month.Month)])
                {
                    flow.Add(tree, group.ToCategoryGroup());
                }

                var partial = (historyStart is { } hs && month < hs) || month.AddMonths(1).AddDays(-1) > today;
                series.Add(new SeriesPointDto($"{month.Year:0000}-{month.Month:00}", DashboardDtos.Round(flow.Income), DashboardDtos.Round(flow.Spending), DashboardDtos.Round(flow.Net), partial));
            }

            AverageDto? average = null;
            Dictionary<Guid, decimal>? typicalByRoot = null;
            if (averageMonths.Count > 0)
            {
                var typical = new Cashflow();
                typicalByRoot = [];
                foreach (var month in averageMonths)
                {
                    foreach (var group in byMonth[(currency, month.Year, month.Month)])
                    {
                        typical.Add(tree, group.ToCategoryGroup());
                        AddSpendingByRoot(tree, group.ToCategoryGroup(), typicalByRoot);
                    }
                }

                var factor = months / averageMonths.Count;
                average = new AverageDto(averageMonths.Count, typical.ToDto(factor));
                foreach (var key in typicalByRoot.Keys.ToList())
                {
                    typicalByRoot[key] *= factor;
                }
            }

            result.Add(new CurrencyOverviewDto(
                currency,
                current.ToDto(),
                comparison,
                average,
                series,
                TopCategories(tree, periodCurrency, typicalByRoot),
                nature.ToDto(),
                pending.TryGetValue(currency, out var p) ? new PendingDto(p.Count, DashboardDtos.Round(p.Net)) : new PendingDto(0, 0m)));
        }

        return Result.Ok(new DashboardOverviewDto(from, to, inProgress, historyStart, result));
    }

    // The uncategorised part has no node when the family never had one; it still needs a key.
    private static Guid RootKey(CashflowEntry entry) => entry.RootId ?? Guid.Empty;

    private static void AddSpendingByRoot(CashflowTree tree, CategoryGroup group, Dictionary<Guid, decimal> into)
    {
        var entry = tree.Of(group.CategoryId);
        var spent = entry.Bucket switch
        {
            CashflowBucket.Spending => -(group.Credits + group.Debits),
            CashflowBucket.Uncategorised => -group.Debits,
            _ => 0m,
        };
        if (entry.Bucket is CashflowBucket.Spending or CashflowBucket.Uncategorised)
        {
            var key = RootKey(entry);
            into[key] = into.GetValueOrDefault(key) + spent;
        }
    }

    private static List<TopCategoryDto> TopCategories(CashflowTree tree, List<CategoryGroup> groups, Dictionary<Guid, decimal>? typicalByRoot)
    {
        var spendingByRoot = new Dictionary<Guid, decimal>();
        var countByRoot = new Dictionary<Guid, int>();
        foreach (var group in groups)
        {
            var entry = tree.Of(group.CategoryId);
            if (entry.Bucket is not (CashflowBucket.Spending or CashflowBucket.Uncategorised))
            {
                continue;
            }

            AddSpendingByRoot(tree, group, spendingByRoot);
            countByRoot[RootKey(entry)] = countByRoot.GetValueOrDefault(RootKey(entry)) + group.Count;
        }

        return [.. spendingByRoot
            .Where(kv => kv.Value > 0m)
            .OrderByDescending(kv => kv.Value)
            .Take(TopCount)
            .Select(kv =>
            {
                var node = kv.Key == Guid.Empty ? null : tree.Tree.Find(kv.Key) as Category;
                return new TopCategoryDto(
                    kv.Key == Guid.Empty ? null : kv.Key,
                    node?.Name ?? "",
                    node?.Color,
                    DashboardDtos.Round(kv.Value),
                    typicalByRoot is null ? null : DashboardDtos.Round(typicalByRoot.GetValueOrDefault(kv.Key)),
                    countByRoot.GetValueOrDefault(kv.Key));
            })];
    }
}
