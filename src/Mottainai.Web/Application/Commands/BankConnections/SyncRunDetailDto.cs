namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record SyncRunDetailDto(
    Guid Id,
    string Status,
    string Trigger,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    int Attempt,
    int TxNew,
    int TxUpdated,
    int TxSkipped,
    string? ErrorCode,
    IReadOnlyList<SyncRunAccountDto> Accounts);
