using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>The booked movements of the period with the biggest amounts (either sign), ten per currency, without internal transfers. Read-only; the raw bank payload never leaves the server.</summary>
public sealed record GetBiggestMovements(DashboardScope Scope) : IRequest<GetBiggestMovements, ValueTask<Result<BiggestMovementsDto>>>;
