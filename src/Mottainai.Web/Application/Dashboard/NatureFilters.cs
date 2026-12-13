using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Dashboard;

/// <summary>Parsing and matching of a <see cref="NatureFilter"/>, so the explorer and the movement list answer "which categories are fixed spending?" the same way <see cref="NatureSpending"/> does.</summary>
public static class NatureFilters
{
    /// <summary>The names the API takes (lower case). Null or empty is no filter; anything else that is not one of the five is refused.</summary>
    public static bool TryParse(string? value, out NatureFilter? filter)
    {
        filter = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "fixed":
                filter = NatureFilter.Fixed;
                return true;
            case "essential":
                filter = NatureFilter.Essential;
                return true;
            case "discretionary":
                filter = NatureFilter.Discretionary;
                return true;
            case "variable":
                filter = NatureFilter.Variable;
                return true;
            case "unassigned":
                filter = NatureFilter.Unassigned;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Whether a category counts in that part of the spending: only the Spending bucket (expense and refund categories) has a nature, so income, transfer and saving categories never match, whatever their nature is
    /// (none). The uncategorised part has no nature, so it belongs to <see cref="NatureFilter.Unassigned"/>.
    /// </summary>
    public static bool Matches(this NatureFilter filter, CashflowEntry entry) =>
        entry.Bucket switch
        {
            CashflowBucket.Spending => filter switch
            {
                NatureFilter.Fixed => entry.Nature == CategoryNature.Fixed,
                NatureFilter.Essential => entry.Nature == CategoryNature.Essential,
                NatureFilter.Discretionary => entry.Nature == CategoryNature.Discretionary,
                NatureFilter.Variable => entry.Nature == CategoryNature.Variable,
                _ => entry.Nature is null,
            },
            CashflowBucket.Uncategorised => filter == NatureFilter.Unassigned,
            _ => false,
        };
}
