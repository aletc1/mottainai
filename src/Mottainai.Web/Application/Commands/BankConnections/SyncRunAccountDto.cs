namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>What one run did for one account. <paramref name="Strategy"/> is the history depth the bank gave (<c>longest</c>, <c>10y</c> ... <c>90d</c>) or <c>incremental</c>; <paramref name="ErrorCode"/> is a failure or a warning.</summary>
public sealed record SyncRunAccountDto(
    Guid AccountId,
    string AccountName,
    string? IbanMasked,
    string Status,
    int TxNew,
    int TxUpdated,
    int TxSkipped,
    int TxReconciled,
    int TxCancelled,
    int TxMissing,
    DateOnly? OldestBookingDate,
    DateOnly? NewestBookingDate,
    string? Strategy,
    string? ErrorCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);
