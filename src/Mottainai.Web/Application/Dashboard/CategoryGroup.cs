namespace Mottainai.Web.Application.Dashboard;

/// <summary>The booked movements of one category in one currency: credits and debits kept apart (debits are negative), because the uncategorised part counts by sign.</summary>
public sealed record CategoryGroup(Guid? CategoryId, string Currency, decimal Credits, decimal Debits, int Count);
