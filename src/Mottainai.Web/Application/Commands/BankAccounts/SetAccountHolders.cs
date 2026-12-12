using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>Replaces who holds an account and the share of each (see <c>HolderShares</c>). Runs in a tenant scope.</summary>
public sealed record SetAccountHolders(Guid BankAccountId, IReadOnlyList<HolderShare> Holders) : IRequest<SetAccountHolders, ValueTask>;
