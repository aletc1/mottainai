namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record BankConnectionDetailDto(BankConnectionDto Connection, IReadOnlyList<ConnectionAccountDto> Accounts, IReadOnlyList<SyncRunDetailDto> Runs);
