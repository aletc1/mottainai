namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>One node of a tree as the screens show it. <c>Nature</c> is the node's own (null when it inherits) and <c>EffectiveNature</c> the one that counts.</summary>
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
    int TransactionCount);
