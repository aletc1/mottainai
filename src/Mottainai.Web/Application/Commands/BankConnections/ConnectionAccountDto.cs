namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>
/// An account a connection grants. <paramref name="ImportedHere"/> is false for an account another connection already imports (a joint account both members connected):
/// <paramref name="ImportedThroughConnectionId"/> says which, and nothing is counted twice.
/// </summary>
public sealed record ConnectionAccountDto(
    Guid Id,
    string? DisplayName,
    string? Name,
    string? IbanMasked,
    string Currency,
    string Kind,
    bool IsActive,
    IReadOnlyList<AccountHolderDto> Holders,
    bool ImportedHere,
    Guid? ImportedThroughConnectionId,
    string? ImportedThroughOwnerName);
