namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>
/// What connecting a bank produced. <paramref name="DuplicateAccounts"/> are accounts another family member's active connection already imports (a joint account): this connection
/// grants them too but does not import them again, so nothing is counted twice. <paramref name="SkippedAccounts"/> are accounts the bank described too poorly to keep.
/// </summary>
public sealed record CompletedConnectionDto(Guid ConnectionId, bool Reconnected, int Accounts, int DuplicateAccounts, int SkippedAccounts);
