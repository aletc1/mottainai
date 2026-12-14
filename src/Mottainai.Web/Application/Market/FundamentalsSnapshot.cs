namespace Mottainai.Web.Application.Market;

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
