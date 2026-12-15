namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// One fiscal year of a stock's accounts. <c>DebtIncludesLeases</c> says whether <c>NetDebt</c> counts lease liabilities (it does for Yahoo). Shares are counts, never converted. <c>Source</c> is where
/// this year came from (<c>sec</c>, <c>esef</c>, <c>yahoo-fundamentals</c>); an official year carries the filing's form, the day it was filed (<c>DateBasis</c> says whether that is the filing date or a
/// later, conservative one) and, per figure, the flags it was built with (<c>inferred</c>, <c>derived</c>…).
/// </summary>
public sealed record AnnualYearDto(
    int FiscalYear,
    DateOnly PeriodEnd,
    decimal? Revenue,
    decimal? OperatingIncome,
    decimal? NetIncome,
    decimal? FreeCashFlow,
    decimal? NetDebt,
    decimal? DilutedShares,
    bool DebtIncludesLeases,
    string Source,
    string? Form,
    DateOnly? FiledOn,
    string? DateBasis,
    decimal? GrossProfit,
    decimal? Ebitda,
    decimal? EpsDiluted,
    decimal? TotalAssets,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Flags);
