using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// Every category's total for a period, rolled up the tree, in one answer: the spending explorer. Read-only. With <paramref name="Nature"/> only the spending of that nature is rolled up into the nodes; the
/// totals and the nature split stay those of the whole period, so a share "of everything" is still honest.
/// </summary>
public sealed record GetCategoryBreakdown(DashboardScope Scope, NatureFilter? Nature = null) : IRequest<GetCategoryBreakdown, ValueTask<Result<CategoryBreakdownDto>>>;
