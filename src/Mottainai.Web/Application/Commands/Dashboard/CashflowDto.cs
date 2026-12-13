namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// One currency's cash flow for a period. Everything is positive in its own direction: <paramref name="Spending"/> is money out (a refund reduces it) and <paramref name="ToSavings"/> is money moved to savings
/// and investments, which is neither spending nor income. <paramref name="SavingsRate"/> is net over income and null when nothing came in. <paramref name="UncategorisedSpending"/> says how much of the spending has no category yet.
/// </summary>
public sealed record CashflowDto(decimal Income, decimal Spending, decimal ToSavings, decimal Net, decimal? SavingsRate, decimal UncategorisedSpending, int Count);
