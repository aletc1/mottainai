namespace Mottainai.Web.Application.Commands.Dashboard;

public sealed record MoneyFlowDto(DateOnly From, DateOnly To, IReadOnlyList<CurrencyMoneyFlowDto> Currencies);
