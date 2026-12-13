namespace Mottainai.Web.Application.Commands.Dashboard;

public sealed record BiggestMovementsDto(DateOnly From, DateOnly To, IReadOnlyList<CurrencyBiggestMovementsDto> Currencies);
