namespace Mottainai.Web.Application.Dashboard;

/// <summary>A <see cref="CategoryGroup"/> within one calendar month.</summary>
public sealed record MonthGroup(Guid? CategoryId, string Currency, int Year, int Month, decimal Credits, decimal Debits, int Count)
{
    public CategoryGroup ToCategoryGroup() => new(CategoryId, Currency, Credits, Debits, Count);
}
