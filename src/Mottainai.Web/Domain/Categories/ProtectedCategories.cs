namespace Mottainai.Web.Domain.Categories;

/// <summary>
/// The system nodes the rules and the totals rely on: internal transfers, savings and investments, refunds and "uncategorised". They can be renamed and can get children, but they are
/// never moved, merged away or archived.
/// </summary>
public static class ProtectedCategories
{
    public const string InternalTransfer = "internal_transfer";
    public const string SavingsInvestments = "savings_investments";
    public const string Refunds = "refunds";
    public const string Uncategorised = "uncategorised";

    private static readonly HashSet<string> Keys = [InternalTransfer, SavingsInvestments, Refunds, Uncategorised];

    public static bool IsProtected(string? key) => key is not null && Keys.Contains(key);
}
