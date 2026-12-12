namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>
/// A node's total for a period with the breakdown by its direct children: booked movements only ([0010](docs/decisions/0010-pending-in-totals.md)); the pending ones are a separate subtotal that is never added
/// to it. Internal transfers are excluded (unless the node is itself a transfer category); a refund (a movement of type Refund) nets against its category because the total is a plain signed sum.
/// <c>ChildrenOverlap</c> is true for a tag node whose children share movements: the children then add up to more than the total (<c>OverlapCount</c> movements are counted more than once).
/// A <c>NodeId</c> of null is the whole tree.
/// </summary>
public sealed record NodeSummaryDto(
    string Kind,
    Guid? NodeId,
    string Path,
    DateOnly? From,
    DateOnly? To,
    IReadOnlyList<AmountTotalDto> Totals,
    IReadOnlyList<BreakdownItemDto> Breakdown,
    IReadOnlyList<AmountTotalDto> Pending,
    bool ChildrenOverlap,
    int OverlapCount);
