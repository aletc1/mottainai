namespace Mottainai.Web.Application.Dashboard;

/// <summary>Where a movement's category puts it in the family's cash flow (docs/dashboard.md section 1).</summary>
public enum CashflowBucket
{
    /// <summary>Internal transfers: neither income nor spending.</summary>
    Excluded,
    Income,

    /// <summary>Expense and refund categories: a refund reduces spending.</summary>
    Spending,

    /// <summary>Money moved to savings and investments: not spending and not income.</summary>
    Saving,

    /// <summary>No category (or the "uncategorised" node): by sign, credits are income and debits are spending.</summary>
    Uncategorised,
}
