using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>Renames a node. Paths are made of ids, so nothing else changes. Siblings cannot share a name, whatever the case.</summary>
public sealed record RenameNode(TreeKind Kind, Guid Id, string Name, ChangeOrigin Origin) : IRequest<RenameNode, ValueTask<Result>>;
