namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record SyncRunSummaryDto(Guid Id, string Status, string Trigger, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, int TxNew, int TxUpdated, int TxSkipped, string? ErrorCode);
