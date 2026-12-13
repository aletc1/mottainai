namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>The whole category tree for one currency, flat (every node says its parent), with the totals the same rules give and the spending by nature, so the explorer drills down without another call.</summary>
public sealed record CurrencyBreakdownDto(string Currency, CashflowDto Totals, NatureSplitDto Nature, PendingDto Pending, IReadOnlyList<BreakdownNodeDto> Nodes);
