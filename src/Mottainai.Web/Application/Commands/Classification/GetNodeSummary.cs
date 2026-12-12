using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>A node's total for a period with the breakdown by its direct children (a null node is the whole tree, which also reports what is uncategorised). Read-only.</summary>
public sealed record GetNodeSummary(TotalsScope Scope) : IRequest<GetNodeSummary, ValueTask<Result<NodeSummaryDto>>>;
