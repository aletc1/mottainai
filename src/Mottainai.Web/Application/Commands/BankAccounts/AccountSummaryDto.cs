namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>
/// One month of one account, booked movements only for the sums and the dates (the banking app lists those); the pending ones are counted apart. <paramref name="Debits"/> is negative.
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
    AccountOverallDto Overall);
