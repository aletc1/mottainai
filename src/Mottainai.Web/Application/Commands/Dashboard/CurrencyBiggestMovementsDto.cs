namespace Mottainai.Web.Application.Commands.Dashboard;

public sealed record CurrencyBiggestMovementsDto(string Currency, IReadOnlyList<BiggestMovementDto> Items);
