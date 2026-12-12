using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed record ListBankAccounts : IRequest<ListBankAccounts, ValueTask<IReadOnlyList<BankAccountDto>>>;
