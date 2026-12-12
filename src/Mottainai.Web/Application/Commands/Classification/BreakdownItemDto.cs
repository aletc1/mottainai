namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>
/// One part of a node's total. <c>Role</c> is <c>Child</c> (a direct child, with its whole subtree), <c>Self</c> (movements assigned to the node itself, not to a child) or
/// <c>Uncategorised</c> (only in the summary of the whole category tree: no category, or the "uncategorised" node).
/// </summary>
public sealed record BreakdownItemDto(Guid? NodeId, string Name, string Path, string Role, IReadOnlyList<AmountTotalDto> Totals);
