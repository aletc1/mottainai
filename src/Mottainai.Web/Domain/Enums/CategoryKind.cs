namespace Mottainai.Web.Domain.Enums;

/// <summary>Special categories (transfer, saving, refund) are not expenses.</summary>
public enum CategoryKind
{
    Expense,
    Income,
    Transfer,
    Saving,
    Refund,
}
