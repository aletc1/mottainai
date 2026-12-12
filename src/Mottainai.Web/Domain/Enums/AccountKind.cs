namespace Mottainai.Web.Domain.Enums;

/// <summary>What the family calls the account. Defaulted from the bank's <c>cash_account_type</c> and editable; the sync never overwrites it.</summary>
public enum AccountKind
{
    Current,
    Card,
    Savings,
    Other,
}
