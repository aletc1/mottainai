namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed record AccountOverallDto(int BookedCount, int PendingCount, DateOnly? Oldest, DateOnly? Newest);
