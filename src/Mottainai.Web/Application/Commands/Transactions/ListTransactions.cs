using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>
/// One page of the family's movements, filtered by account, by holder (the accounts that person holds), by booking date range, by text in the description or the counterparty, by category or tag
/// node (with its descendants), uncategorised, amount range, sign (<c>debit</c>/<c>credit</c>), movement type and status. <see cref="Joint"/> keeps the accounts that have more than one holder. Without a status the list holds booked and pending movements;
/// <c>Superseded</c> and <c>Cancelled</c> ones are shown only when asked for. <paramref name="Flag"/> <c>missing</c> lists the booked movements the bank stopped returning, for review
/// (docs/decisions/0010-pending-in-totals.md). <paramref name="Sort"/> is <c>date</c> (default) or <c>amount</c>, descending unless <paramref name="Ascending"/>.
/// </summary>
public sealed record ListTransactions(
    Guid? AccountId,
    Guid? HolderUserId,
    DateOnly? From,
    DateOnly? To,
    string? Search,
    string? Status,
    int Page,
    int PageSize,
    string? Flag = null,
    Guid? CategoryId = null,
    bool Uncategorised = false,
    Guid? TagId = null,
    decimal? MinAmount = null,
    decimal? MaxAmount = null,
    string? Sign = null,
    string? MovementType = null,
    string? Sort = null,
    bool Ascending = false)
    : IRequest<ListTransactions, ValueTask<Result<TransactionPageDto>>>
{
    /// <summary>Only the accounts that have more than one holder (S10's "joint" view); not combined with a holder.</summary>
    public bool Joint { get; init; }

    /// <summary>Only the spending of one nature: <c>fixed</c>, <c>essential</c>, <c>discretionary</c> or <c>unassigned</c> (the dashboard's split).</summary>
    public string? Nature { get; init; }
}
