using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>What the family decides about an account: its alias, its kind, whether it is imported and counted, and who holds it with what share.</summary>
public sealed record UpdateBankAccount(Guid BankAccountId, string? Alias, string Kind, bool IsActive, IReadOnlyList<HolderShare> Holders) : IRequest<UpdateBankAccount, ValueTask<Result>>;
