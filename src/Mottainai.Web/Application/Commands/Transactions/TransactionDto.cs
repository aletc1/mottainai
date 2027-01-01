namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>
/// A movement as the screens show it: the mapped fields only. The raw bank payload stays on the server. <paramref name="Amount"/> is signed (credits positive) and <paramref name="Currency"/> is
/// the movement's own, never assumed. <paramref name="MissingFromSource"/> says the bank stopped returning it and a person should look (it still counts). The classification fields say where the
/// movement stands: its category (null is uncategorised), its type, who decided (<c>Manual</c>, <c>Rule</c>, <c>Mcc</c>, <c>System</c>, or null), whether a person locked it against rules, and its tags.
/// <paramref name="CardAccountId"/> is set on a bank charge that pays an imported card's bill: it is in no total.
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
    bool MissingFromSource,
    Guid? CategoryId,
    string? CategoryPath,
    string MovementType,
    string? ClassificationSource,
    bool ManualLocked,
    Guid? RuleId,
    IReadOnlyList<TransactionTagDto> Tags,
    Guid? CardAccountId = null,
    string? CardName = null);
