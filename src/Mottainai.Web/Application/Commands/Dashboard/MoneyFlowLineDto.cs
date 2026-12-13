namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// One step of "where did the money go". <paramref name="Kind"/> is <c>Income</c>, <c>Spending</c>, <c>Net</c> (income minus spending, a subtotal), <c>Saving</c>, <c>Transfer</c>, <c>OwnAccounts</c> or <c>Change</c> (the total).
/// <paramref name="Amount"/> is signed, money in positive, so the lines of a currency add up to the change in cash. Saving and Transfer lines carry the node they come from (<paramref name="NodeId"/>, <paramref name="Name"/>); the others are named by the app.
/// <paramref name="Count"/> is 0 where it does not apply.
/// </summary>
public sealed record MoneyFlowLineDto(string Kind, Guid? NodeId, string? Name, decimal Amount, int Count);
