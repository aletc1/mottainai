using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>Adds a card to the family's home page (at the end). Moves no movement; it only saves how to look at them.</summary>
public sealed record CreateDashboardCard(string Title, IReadOnlyList<DashboardCardRowInput> Rows, ChangeOrigin Origin, bool ShowAllTime = true) : IRequest<CreateDashboardCard, ValueTask<Result<CreatedCardDto>>>;
