namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>The home page for one currency. Amounts of different currencies are never added, so each has its own block.</summary>
public sealed record CurrencyOverviewDto(
    string Currency,
    CashflowDto Period,
    ComparisonDto? LastYear,
    AverageDto? Average,
    IReadOnlyList<SeriesPointDto> Series,
    IReadOnlyList<TopCategoryDto> TopCategories,
    IReadOnlyList<TopIncomeDto> TopIncome,
    NatureSplitDto Nature,
    PendingDto Pending);
