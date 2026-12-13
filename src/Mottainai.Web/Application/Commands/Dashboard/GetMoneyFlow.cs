using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// "Where did the money go?": income, spending, what is left of them, then what moved to savings and investments and through loans and other transfer categories, ending in the change in cash, which is the signed sum of
/// every booked movement of the period. Read-only.
/// </summary>
public sealed record GetMoneyFlow(DashboardScope Scope) : IRequest<GetMoneyFlow, ValueTask<Result<MoneyFlowDto>>>;
