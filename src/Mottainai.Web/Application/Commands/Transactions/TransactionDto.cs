namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>
/// A movement as the screens show it: the mapped fields only. The raw bank payload stays on the server. <paramref name="Amount"/> is signed (credits positive) and <paramref name="Currency"/> is
/// the movement's own, never assumed. <paramref name="MissingFromSource"/> says the bank stopped returning it and a person should look (it still counts).
/// </summary>
public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    DateOnly BookingDate,
    DateOnly? ValueDate,
    decimal Amount,
    string Currency,
    string Status,
    string? CounterpartyName,
    string? Description,
    bool MissingFromSource);
