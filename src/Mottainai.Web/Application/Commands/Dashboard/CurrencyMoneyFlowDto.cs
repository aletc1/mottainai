namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>The steps from income to the change in cash, for one currency, with the pending movements apart.</summary>
public sealed record CurrencyMoneyFlowDto(string Currency, IReadOnlyList<MoneyFlowLineDto> Lines, PendingDto Pending);
