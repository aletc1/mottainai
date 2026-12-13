using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>Removes a card and its rows. A card is configuration, not data: the movements it added up are untouched.</summary>
public sealed record DeleteDashboardCard(Guid Id, ChangeOrigin Origin) : IRequest<DeleteDashboardCard, ValueTask<Result>>;
