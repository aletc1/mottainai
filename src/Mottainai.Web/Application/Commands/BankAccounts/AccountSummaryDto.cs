namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>
/// One month of one account, booked movements only for the sums and the dates (the banking app lists those); the pending ones are counted and added up apart (<paramref name="PendingNet"/>), never into the totals (docs/decisions/0010-pending-in-totals.md). <paramref name="Debits"/> is negative.
/// <paramref name="Overall"/> is everything imported, whatever the month: how far back the history goes.
/// </summary>
public sealed record AccountSummaryDto(
    Guid AccountId,
    string Currency,
    string Month,
    int BookedCount,
    int PendingCount,
    DateOnly? FirstDate,
    DateOnly? LastDate,
    decimal Credits,
    decimal Debits,
    decimal Net,
    decimal PendingNet,
    AccountOverallDto Overall);
