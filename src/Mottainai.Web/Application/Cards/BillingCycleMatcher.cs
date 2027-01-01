namespace Mottainai.Web.Application.Cards;

/// <summary>
/// Explains each bill of a card with a run of its purchases (docs/credit-cards.md). Banks close the cycle on different days, so no day is assumed: it looks for consecutive purchase dates that
/// add up to the bill to the cent, where a refund may be left for the next bill. It only informs (what to propose at setup, what to tell a person): it never decides what is counted.
/// </summary>
public static class BillingCycleMatcher
{
    /// <summary>Charges this close are one bill (a bank may split it in two lines).</summary>
    private const int SameBillDays = 3;

    /// <summary>The cycle closes at most this long before the bill is charged.</summary>
    private const int MaxLagDays = 31;

    private const int MaxCycleDays = 35;

    public static IReadOnlyList<CycleCheck> Match(IEnumerable<CardCharge> charges, IEnumerable<CardPurchase> purchases)
    {
        var bills = new List<(DateOnly Date, DateOnly Last, decimal Amount)>();
        foreach (var charge in charges.OrderBy(c => c.Date))
        {
            if (bills.Count > 0 && charge.Date.DayNumber - bills[^1].Last.DayNumber <= SameBillDays)
            {
                bills[^1] = (bills[^1].Date, charge.Date, bills[^1].Amount + charge.Amount);
            }
            else
            {
                bills.Add((charge.Date, charge.Date, charge.Amount));
            }
        }

        // Spending positive, by day.
        var days = purchases.GroupBy(p => p.Date)
            .OrderBy(g => g.Key)
            .Select(g => (Date: g.Key, Spent: -g.Where(p => p.Amount < 0).Sum(p => p.Amount), Refunded: -g.Where(p => p.Amount > 0).Sum(p => p.Amount)))
            .ToList();
        var result = new List<CycleCheck>();
        var closed = DateOnly.MinValue;
        var carried = 0m;
        foreach (var bill in bills)
        {
            var open = days.Where(d => d.Date > closed && d.Date <= bill.Date).ToList();
            if (Find(open, bill.Date, bill.Amount, carried) is { } found)
            {
                result.Add(new CycleCheck(bill.Date, bill.Amount, bill.Amount, CycleStatus.Matched, found.From, found.To));
                closed = found.To;
                carried = found.Carried;
                continue;
            }

            var near = open.Where(d => d.Date > bill.Date.AddDays(-MaxCycleDays)).ToList();
            result.Add(near.Count == 0
                ? new CycleCheck(bill.Date, bill.Amount, 0m, CycleStatus.NoDetail, null, null)
                : new CycleCheck(bill.Date, bill.Amount, near.Sum(d => d.Spent + d.Refunded), CycleStatus.Differs, near[0].Date, near[^1].Date));
        }

        return result;
    }

    /// <summary>The latest closing day first, and for it the widest run.</summary>
    private static (DateOnly From, DateOnly To, decimal Carried)? Find(List<(DateOnly Date, decimal Spent, decimal Refunded)> days, DateOnly charged, decimal amount, decimal carried)
    {
        for (var end = days.Count - 1; end >= 0 && days[end].Date >= charged.AddDays(-MaxLagDays); end--)
        {
            for (var start = 0; start <= end; start++)
            {
                if (days[end].Date.DayNumber - days[start].Date.DayNumber > MaxCycleDays)
                {
                    continue;
                }

                var run = days.GetRange(start, end - start + 1);
                var spent = run.Sum(d => d.Spent);
                var refunded = run.Sum(d => d.Refunded);
                if (spent + refunded + carried == amount)
                {
                    return (days[start].Date, days[end].Date, 0m);
                }

                if (refunded != 0m && spent + carried == amount)
                {
                    return (days[start].Date, days[end].Date, refunded);
                }
            }
        }

        return null;
    }
}
