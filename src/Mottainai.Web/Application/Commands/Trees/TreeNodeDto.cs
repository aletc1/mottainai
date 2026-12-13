using Mottainai.Web.Application.Commands.Classification;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>
/// One node of a tree as the screens show it. <c>Nature</c> is the node's own (null when it inherits) and <c>EffectiveNature</c> the one that counts. <c>TransactionCount</c> and <c>BookedTotals</c> are about the movements
/// directly on the node, not its subtree: the count includes pending ones, the totals are booked only (one signed sum per currency, never added across currencies; a tag's movements can be on other tags too).
/// </summary>
public sealed record TreeNodeDto(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Path,
    int Depth,
    string? Key,
    string? Kind,
    string? Nature,
    string? EffectiveNature,
    string? Color,
    bool IsActive,
    bool IsProtected,
    int TransactionCount,
    IReadOnlyList<AmountTotalDto> BookedTotals);
