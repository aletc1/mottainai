namespace Mottainai.Web.Application.Commands.Market;

/// <summary>One fiscal year of a stock's accounts. <c>DebtIncludesLeases</c> says whether <c>NetDebt</c> counts lease liabilities (it does for Yahoo). Shares are counts, never converted.</summary>
public sealed record AnnualYearDto(
    int FiscalYear,
    DateOnly PeriodEnd,
    decimal? Revenue,
    decimal? OperatingIncome,
    decimal? NetIncome,
    decimal? FreeCashFlow,
    decimal? NetDebt,
    decimal? DilutedShares,
    bool DebtIncludesLeases);
