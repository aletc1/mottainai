using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>
/// Creates a node of the category or tag tree, by <paramref name="Name"/> under <paramref name="ParentId"/>, or by <paramref name="Path"/> ("Housekeeping/Taxes") below it, creating the
/// missing ancestors. A node that already exists is returned, not an error, so a client can repeat the call. <paramref name="CategoryKind"/> applies to a new top-level category only;
/// nature and colour to the node asked for (a null nature inherits the parent's).
/// </summary>
public sealed record CreateNode(
    TreeKind Kind,
    Guid? ParentId,
    string? Name,
    string? Path,
    CategoryKind? CategoryKind,
    CategoryNature? Nature,
    string? Color,
    ChangeOrigin Origin) : IRequest<CreateNode, ValueTask<Result<CreatedNodeDto>>>;
