namespace Mottainai.Web.Application.Commands.DashboardCards;

public sealed record DashboardCardsDto(DateOnly From, DateOnly To, IReadOnlyList<DashboardCardDto> Cards);
