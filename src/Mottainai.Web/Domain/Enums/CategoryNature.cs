namespace Mottainai.Web.Domain.Enums;

/// <summary>
/// How avoidable a spending category is. <see cref="Variable"/> is spending that depends on what the family earns (income tax, VAT): it is zero when income is zero, unlike <see cref="Fixed"/>.
/// Stored as text, and new values go at the end.
/// </summary>
public enum CategoryNature
{
    Fixed,
    Essential,
    Discretionary,
    Variable,
}
