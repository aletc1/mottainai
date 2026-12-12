using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankAccounts;

/// <summary>The numbers to compare with the banking app: for one month (<c>yyyy-MM</c>, the current one when empty) how many movements, between which dates, and the sum of credits and of debits.</summary>
public sealed record GetAccountSummary(Guid BankAccountId, string? Month) : IRequest<GetAccountSummary, ValueTask<Result<AccountSummaryDto>>>;
