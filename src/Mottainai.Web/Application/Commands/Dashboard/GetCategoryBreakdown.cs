using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>Every category's total for a period, rolled up the tree, in one answer: the spending explorer. Read-only.</summary>
public sealed record GetCategoryBreakdown(DashboardScope Scope) : IRequest<GetCategoryBreakdown, ValueTask<Result<CategoryBreakdownDto>>>;
