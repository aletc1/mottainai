using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>
/// One page of the family's movements, newest first, filtered by account, by holder (the accounts that person holds), by booking date range, by text in the description or the counterparty
/// and by status (<c>Booked</c> or <c>Pending</c>).
/// </summary>
public sealed record ListTransactions(Guid? AccountId, Guid? HolderUserId, DateOnly? From, DateOnly? To, string? Search, string? Status, int Page, int PageSize)
    : IRequest<ListTransactions, ValueTask<Result<TransactionPageDto>>>;
