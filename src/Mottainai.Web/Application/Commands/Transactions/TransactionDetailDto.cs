namespace Mottainai.Web.Application.Commands.Transactions;

public sealed record TransactionDetailDto(
    TransactionDto Transaction,
    string? Mcc,
    string? BankTxCode,
    string? BankTxSubCode,
    string? EntryReference,
    string MovementType,
    Guid? SupersededById,
    DateTimeOffset ImportedAt,
    DateTimeOffset UpdatedAt);
