using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>
/// One page of the family's movements, newest first, filtered by account, by holder (the accounts that person holds), by booking date range, by text in the description or the counterparty
/// and by status. Without a status the list holds booked and pending movements; <c>Superseded</c> and <c>Cancelled</c> ones (a pending movement that a booked one replaced, or that never booked) are
/// shown only when asked for. <paramref name="Flag"/> <c>missing</c> lists the booked movements the bank stopped returning, for review (docs/decisions/0010-pending-in-totals.md).
/// </summary>
public sealed record ListTransactions(Guid? AccountId, Guid? HolderUserId, DateOnly? From, DateOnly? To, string? Search, string? Status, int Page, int PageSize, string? Flag = null)
    : IRequest<ListTransactions, ValueTask<Result<TransactionPageDto>>>;
