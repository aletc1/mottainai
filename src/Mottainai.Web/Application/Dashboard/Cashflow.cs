namespace Mottainai.Web.Application.Dashboard;

/// <summary>
/// The family's cash flow in one currency, built group by group. Income and spending follow the category (docs/dashboard.md): income is the income categories plus uncategorised credits, spending is
/// the expense and refund categories plus uncategorised debits (so a refund reduces it); savings are neither. Internal transfers never get here.
/// </summary>
public sealed class Cashflow
{
    public decimal Income { get; private set; }

    public decimal Spending { get; private set; }

    public decimal ToSavings { get; private set; }

    public decimal UncategorisedSpending { get; private set; }

    public int Count { get; private set; }

    public decimal Net => Income - Spending;

    /// <summary>Net savings over income; null when nothing came in, since a rate of nothing says nothing.</summary>
    public decimal? SavingsRate => Income > 0 ? Net / Income : null;

    public void Add(CashflowBucket bucket, decimal credits, decimal debits, int count)
    {
        switch (bucket)
        {
            case CashflowBucket.Excluded:
                return;
            case CashflowBucket.Income:
                Income += credits + debits;
                break;
            case CashflowBucket.Spending:
                Spending -= credits + debits;
                break;
            case CashflowBucket.Saving:
                ToSavings -= credits + debits;
                break;
            case CashflowBucket.Uncategorised:
                Income += credits;
                Spending -= debits;
                UncategorisedSpending -= debits;
                break;
        }

        Count += count;
    }

    public void Add(CashflowTree tree, CategoryGroup group) => Add(tree.Of(group.CategoryId).Bucket, group.Credits, group.Debits, group.Count);
}
