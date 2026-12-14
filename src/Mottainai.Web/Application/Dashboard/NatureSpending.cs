using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Dashboard;

/// <summary>Spending added up by how avoidable the category is (or whether it follows income); spending with no nature (and the uncategorised part) is kept apart.</summary>
public sealed class NatureSpending
{
    public decimal Fixed { get; private set; }

    public decimal Essential { get; private set; }

    public decimal Discretionary { get; private set; }

    public decimal Variable { get; private set; }

    public decimal Unassigned { get; private set; }

    public void Add(CashflowTree tree, CategoryGroup group)
    {
        var entry = tree.Of(group.CategoryId);
        switch (entry.Bucket)
        {
            case CashflowBucket.Uncategorised:
                Unassigned -= group.Debits;
                break;
            case CashflowBucket.Spending:
                var spent = -(group.Credits + group.Debits);
                switch (entry.Nature)
                {
                    case CategoryNature.Fixed:
                        Fixed += spent;
                        break;
                    case CategoryNature.Essential:
                        Essential += spent;
                        break;
                    case CategoryNature.Discretionary:
                        Discretionary += spent;
                        break;
                    case CategoryNature.Variable:
                        Variable += spent;
                        break;
                    default:
                        Unassigned += spent;
                        break;
                }

                break;
        }
    }
}
