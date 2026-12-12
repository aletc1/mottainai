namespace Mottainai.Web.Application.Commands.Dashboard;

public sealed record CategoryBreakdownDto(DateOnly From, DateOnly To, IReadOnlyList<CurrencyBreakdownDto> Currencies);
