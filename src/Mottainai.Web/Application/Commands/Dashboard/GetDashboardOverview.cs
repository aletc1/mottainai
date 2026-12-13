using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>The home page: the period's cash flow against the same period last year and against a typical one, the last twelve months, the top categories and the pending movements. Read-only.</summary>
public sealed record GetDashboardOverview(DashboardScope Scope) : IRequest<GetDashboardOverview, ValueTask<Result<DashboardOverviewDto>>>;
