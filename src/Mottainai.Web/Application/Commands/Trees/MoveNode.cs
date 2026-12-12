using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>
/// Moves a node, with its descendants, under another node or to the top level (<paramref name="NewParentId"/> null). The paths of the whole subtree are rewritten in one save, a node
/// cannot move into itself or its own descendants, and a category takes the kind of its new tree.
/// </summary>
public sealed record MoveNode(TreeKind Kind, Guid Id, Guid? NewParentId, ChangeOrigin Origin) : IRequest<MoveNode, ValueTask<Result>>;
