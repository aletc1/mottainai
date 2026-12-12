using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>The whole tree of the family in display order (parents before children), with how many movements each node holds directly. Archived nodes only when asked for.</summary>
public sealed record GetTree(TreeKind Kind, bool IncludeArchived) : IRequest<GetTree, ValueTask<Result<IReadOnlyList<TreeNodeDto>>>>;
