using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// What a person (or a model) can filter movements by, shared by the explorer, the search and bulk reclassification. A category or tag node includes its descendants; amounts are signed
/// (credits positive). <paramref name="Status"/> null means booked and pending, never the movements a booked one replaced or that were cancelled.
/// </summary>
public sealed record TransactionFilter(
    string? Text = null,
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? AccountId = null,
    Guid? HolderUserId = null,
    Guid? CategoryId = null,
    bool Uncategorised = false,
    Guid? TagId = null,
    decimal? MinAmount = null,
    decimal? MaxAmount = null,
    string? Sign = null,
    MovementType? MovementType = null,
    TransactionStatus? Status = null,
    bool MissingFromSource = false)
{
    /// <summary>Only the movements of accounts that have more than one holder (S10's "joint" view); not combined with a holder.</summary>
    public bool JointOnly { get; init; }

    /// <summary>Only the spending of that nature (the dashboard's fixed, essential, discretionary split); intersected with <c>CategoryId</c> when both are given.</summary>
    public NatureFilter? Nature { get; init; }
}
