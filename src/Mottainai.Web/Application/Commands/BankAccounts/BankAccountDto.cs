using Mottainai.Web.Application.Commands.BankConnections;

namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>
/// An account as the family sees it. <paramref name="Balance"/> is the one balance to show (the first of the bank's types in a fixed order of preference) and <paramref name="Balances"/> every
/// type the bank reports, each the latest. <paramref name="LastImportAt"/> is when this account was last imported successfully.
/// A card imported from files has no <paramref name="ConnectionId"/> and the status <c>Imported</c>.
/// </summary>
public sealed record BankAccountDto(
    Guid Id,
    string? DisplayName,
    string? Name,
    string? Product,
    string? IbanMasked,
    string Currency,
    string Kind,
    bool IsActive,
    IReadOnlyList<AccountHolderDto> Holders,
    Guid? ConnectionId,
    string BankName,
    string ConnectionStatus,
    string? ConnectionOwnerName,
    DateTimeOffset? LastImportAt,
    AccountBalanceDto? Balance,
    IReadOnlyList<AccountBalanceDto> Balances);
