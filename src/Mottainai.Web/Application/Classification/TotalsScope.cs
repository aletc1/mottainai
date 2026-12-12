using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>What a total is about: a node of one tree (null is the whole tree), a period, and optionally one account or one person's share.</summary>
public sealed record TotalsScope(TreeKind Kind, Guid? NodeId, DateOnly? From, DateOnly? To, Guid? HolderUserId, Guid? AccountId)
{
    /// <summary>Only the accounts that have more than one holder, in full amounts (S10's "joint" view); not combined with a holder.</summary>
    public bool JointOnly { get; init; }
}
