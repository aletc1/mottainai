using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>The family's cards with their values for a period and holder: booked movements only, one total per currency, read through the same query as every other total. Read-only.</summary>
public sealed record GetDashboardCards(DashboardScope Scope) : IRequest<GetDashboardCards, ValueTask<Result<DashboardCardsDto>>>;
