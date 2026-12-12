namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>A balance as the bank reports it (<paramref name="Type"/> is its own code: <c>CLBD</c>, <c>ITBD</c>, <c>ITAV</c>, ...). The amount keeps the bank's sign.</summary>
public sealed record AccountBalanceDto(string Type, decimal Amount, string Currency, DateOnly? ReferenceDate, DateTimeOffset FetchedAt);
