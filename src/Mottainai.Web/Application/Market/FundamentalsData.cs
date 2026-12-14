namespace Mottainai.Web.Application.Market;

/// <summary>One fiscal year as a source states it: the period end, the currency of the accounts, and the figures it has (by <see cref="FundamentalFigures"/> name).</summary>
public sealed record FundamentalsYear(DateOnly PeriodEnd, string Currency, IReadOnlyDictionary<string, decimal> Figures, bool DebtIncludesLeases);

/// <summary>What the source says about the company today: size, valuation, the accounts' currency, the dates of the accounts and of results, and its own sector and industry labels.</summary>
public sealed record FundamentalsSnapshot(
    decimal? MarketCap,
    string? MarketCapCurrency,
    decimal? EnterpriseValue,
    decimal? TrailingPe,
    string? FinancialCurrency,
    DateOnly? LastFiscalYearEnd,
    DateOnly? NextEarningsDate,
    string? Sector,
    string? Industry);

public sealed record FundamentalsData(string Source, IReadOnlyList<FundamentalsYear> Years, FundamentalsSnapshot Snapshot);
