using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>Turns the accumulators into the amounts the API returns: two decimals, and an optional factor for the averages.</summary>
internal static class DashboardDtos
{
    public static CashflowDto ToDto(this Cashflow cashflow, decimal factor = 1m) =>
        new(
            Round(cashflow.Income * factor),
            Round(cashflow.Spending * factor),
            Round(cashflow.ToSavings * factor),
            Round(cashflow.Net * factor),
            cashflow.SavingsRate is { } rate ? decimal.Round(rate, 4) : null,
            Round(cashflow.UncategorisedSpending * factor),
            (int)Math.Round(cashflow.Count * factor));

    public static NatureSplitDto ToDto(this NatureSpending nature) =>
        new(Round(nature.Fixed), Round(nature.Essential), Round(nature.Discretionary), Round(nature.Variable), Round(nature.Unassigned));

    public static decimal Round(decimal value) => decimal.Round(value, 2);
}
