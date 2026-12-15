using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

public static class FundamentalYearQueries
{
    /// <summary>
    /// The same rows without <c>figure_notes</c> (a few kilobytes of JSON on an official row): the funnel and the administrator's coverage read thousands of years and never look at how a figure was built, so
    /// the text is not brought into memory. Use it on no-tracking queries only; a row read this way must never be saved.
    /// </summary>
    public static IQueryable<MarketFundamentalYear> WithoutNotes(this IQueryable<MarketFundamentalYear> years) =>
        years.Select(y => new MarketFundamentalYear
        {
            Id = y.Id, InstrumentId = y.InstrumentId, CompanyId = y.CompanyId, FiscalYear = y.FiscalYear, PeriodEnd = y.PeriodEnd, Currency = y.Currency, Source = y.Source,
            Revenue = y.Revenue, GrossProfit = y.GrossProfit, OperatingIncome = y.OperatingIncome, Ebitda = y.Ebitda, DepreciationAmortization = y.DepreciationAmortization, NetIncome = y.NetIncome,
            EpsDiluted = y.EpsDiluted, OperatingCashFlow = y.OperatingCashFlow, Capex = y.Capex, FreeCashFlow = y.FreeCashFlow, TotalDebt = y.TotalDebt, DebtIncludesLeases = y.DebtIncludesLeases,
            LeaseObligations = y.LeaseObligations, Cash = y.Cash, NetDebt = y.NetDebt, DilutedShares = y.DilutedShares, SharesOutstanding = y.SharesOutstanding, DividendsPaid = y.DividendsPaid,
            TotalAssets = y.TotalAssets, Equity = y.Equity, InterestExpense = y.InterestExpense, PretaxIncome = y.PretaxIncome, IncomeTaxExpense = y.IncomeTaxExpense, FiledOn = y.FiledOn, Accession = y.Accession, Form = y.Form, DateBasis = y.DateBasis,
            FetchedAt = y.FetchedAt, LastConfirmedAt = y.LastConfirmedAt, SupersededAt = y.SupersededAt,
        });
}
