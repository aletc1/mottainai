namespace Mottainai.Web.Application.Market;

/// <summary>One fiscal year as a source states it: the period end, the currency of the accounts, and the figures it has (by <see cref="FundamentalFigures"/> name).</summary>
public sealed record FundamentalsYear(DateOnly PeriodEnd, string Currency, IReadOnlyDictionary<string, decimal> Figures, bool DebtIncludesLeases);
