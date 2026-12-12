using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

/// <summary>
/// Merges a node into another: its movements (or its tags on movements) move to the target, its children move under the target, the rules that name it name the target (a new version each),
/// and the source is archived. All in one transaction. The movements are recorded as a change set of kind Merge; because the merge also changes rules and the tree, that set cannot be
/// undone as a whole. The system nodes cannot be merged away.
/// </summary>
public sealed record MergeNodes(TreeKind Kind, Guid SourceId, Guid TargetId, ChangeOrigin Origin) : IRequest<MergeNodes, ValueTask<Result<MergeResultDto>>>;
