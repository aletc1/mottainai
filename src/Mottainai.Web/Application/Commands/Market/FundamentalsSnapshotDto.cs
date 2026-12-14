namespace Mottainai.Web.Application.Commands.Market;

public sealed record FundamentalsSnapshotDto(
    decimal? MarketCap,
    string? MarketCapCurrency,
    decimal? MarketCapEur,
    decimal? EnterpriseValue,
    decimal? TrailingPe,
    string? FinancialCurrency,
    DateOnly? LastFiscalYearEnd,
    DateOnly? NextEarningsDate,
    string Source,
    DateTimeOffset? FetchedAt);
