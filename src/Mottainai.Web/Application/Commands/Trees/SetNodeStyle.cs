using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>
/// Sets a node's colour and, for a category, its nature (Fixed, Essential, Discretionary or Variable). <paramref name="InheritNature"/> clears the nature so the node takes its parent's again.
/// A null <paramref name="Color"/> clears the colour.
/// </summary>
public sealed record SetNodeStyle(TreeKind Kind, Guid Id, string? Color, CategoryNature? Nature, bool InheritNature, ChangeOrigin Origin) : IRequest<SetNodeStyle, ValueTask<Result>>;
