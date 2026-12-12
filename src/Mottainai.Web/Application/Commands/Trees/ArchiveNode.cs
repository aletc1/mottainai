using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>
/// Archives a node and its descendants (hidden from the pickers and from the rules, history kept), or restores them (<paramref name="Archive"/> false), which needs an active parent.
/// The system nodes cannot be archived.
/// </summary>
public sealed record ArchiveNode(TreeKind Kind, Guid Id, bool Archive, ChangeOrigin Origin) : IRequest<ArchiveNode, ValueTask<Result>>;
