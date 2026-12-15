using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Domain.Market;

/// <summary>
/// One fiscal year of one instrument from one source, in the currency of the accounts (global reference data: ADR 0017). <b>A past year is never overwritten</b>: a changed value makes the old
/// row <c>SupersededAt</c> and a new row, so the table is point in time by construction. At most one current row per instrument, fiscal year and source.
/// </summary>
public sealed class MarketFundamentalYear
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>The instrument a non-official source (Yahoo) wrote this for; null on an official row, which belongs to <see cref="CompanyId"/>. Exactly one of the two is set.</summary>
    public Guid? InstrumentId { get; set; }

    /// <summary>The official company (SEC, ESEF) these accounts are for (INV-5). Instruments reach them through <c>MarketInstrument.OfficialCompanyId</c>.</summary>
    public Guid? CompanyId { get; set; }

    public int FiscalYear { get; set; }

    public DateOnly PeriodEnd { get; set; }

    public required string Currency { get; set; }

    public decimal? Revenue { get; set; }

    public decimal? GrossProfit { get; set; }

    public decimal? OperatingIncome { get; set; }

    public decimal? Ebitda { get; set; }

    public decimal? DepreciationAmortization { get; set; }

    public decimal? NetIncome { get; set; }

    public decimal? EpsDiluted { get; set; }

    public decimal? OperatingCashFlow { get; set; }

    public decimal? Capex { get; set; }

    public decimal? FreeCashFlow { get; set; }

    public decimal? TotalDebt { get; set; }

    /// <summary>Whether <see cref="TotalDebt"/> includes lease obligations (Yahoo's does).</summary>
    public bool DebtIncludesLeases { get; set; }

    public decimal? LeaseObligations { get; set; }

    public decimal? Cash { get; set; }

    public decimal? NetDebt { get; set; }

    public decimal? DilutedShares { get; set; }

    public decimal? SharesOutstanding { get; set; }

    public decimal? DividendsPaid { get; set; }

    public decimal? TotalAssets { get; set; }

    public decimal? Equity { get; set; }

    public decimal? InterestExpense { get; set; }

    /// <summary>Profit before income tax (INV-7b): with <see cref="IncomeTaxExpense"/> it gives the effective tax rate the ROIC check uses.</summary>
    public decimal? PretaxIncome { get; set; }

    public decimal? IncomeTaxExpense { get; set; }

    public required string Source { get; set; }

    /// <summary>The day the filing that states these values was filed (official rows): "as known on X" is the version with the latest <c>FiledOn</c> at or before X.</summary>
    public DateOnly? FiledOn { get; set; }

    public string? Accession { get; set; }

    public string? Form { get; set; }

    /// <summary><c>filed</c>, or for ESEF <c>published</c> / <c>date-added</c> (a conservative, late date).</summary>
    public string? DateBasis { get; set; }

    /// <summary>JSON: per figure, the concept it came from, its original unit and the flags (<c>inferred</c>, <c>derived</c>, <c>depreciation-only</c>…).</summary>
    public string? FigureNotes { get; set; }

    public DateTimeOffset FetchedAt { get; set; }

    /// <summary>The last time a fetch saw exactly these values.</summary>
    public DateTimeOffset LastConfirmedAt { get; set; }

    /// <summary>Null while this is the current row; the moment a later fetch stated other values for the year.</summary>
    public DateTimeOffset? SupersededAt { get; set; }

    private static readonly Dictionary<string, (Func<MarketFundamentalYear, decimal?> Get, Action<MarketFundamentalYear, decimal?> Set)> Accessors =
        new(StringComparer.Ordinal)
        {
            [FundamentalFigures.Revenue] = (y => y.Revenue, (y, v) => y.Revenue = v),
            [FundamentalFigures.GrossProfit] = (y => y.GrossProfit, (y, v) => y.GrossProfit = v),
            [FundamentalFigures.OperatingIncome] = (y => y.OperatingIncome, (y, v) => y.OperatingIncome = v),
            [FundamentalFigures.Ebitda] = (y => y.Ebitda, (y, v) => y.Ebitda = v),
            [FundamentalFigures.DepreciationAmortization] = (y => y.DepreciationAmortization, (y, v) => y.DepreciationAmortization = v),
            [FundamentalFigures.NetIncome] = (y => y.NetIncome, (y, v) => y.NetIncome = v),
            [FundamentalFigures.EpsDiluted] = (y => y.EpsDiluted, (y, v) => y.EpsDiluted = v),
            [FundamentalFigures.OperatingCashFlow] = (y => y.OperatingCashFlow, (y, v) => y.OperatingCashFlow = v),
            [FundamentalFigures.Capex] = (y => y.Capex, (y, v) => y.Capex = v),
            [FundamentalFigures.FreeCashFlow] = (y => y.FreeCashFlow, (y, v) => y.FreeCashFlow = v),
            [FundamentalFigures.TotalDebt] = (y => y.TotalDebt, (y, v) => y.TotalDebt = v),
            [FundamentalFigures.LeaseObligations] = (y => y.LeaseObligations, (y, v) => y.LeaseObligations = v),
            [FundamentalFigures.Cash] = (y => y.Cash, (y, v) => y.Cash = v),
            [FundamentalFigures.NetDebt] = (y => y.NetDebt, (y, v) => y.NetDebt = v),
            [FundamentalFigures.DilutedShares] = (y => y.DilutedShares, (y, v) => y.DilutedShares = v),
            [FundamentalFigures.SharesOutstanding] = (y => y.SharesOutstanding, (y, v) => y.SharesOutstanding = v),
            [FundamentalFigures.DividendsPaid] = (y => y.DividendsPaid, (y, v) => y.DividendsPaid = v),
            [FundamentalFigures.TotalAssets] = (y => y.TotalAssets, (y, v) => y.TotalAssets = v),
            [FundamentalFigures.Equity] = (y => y.Equity, (y, v) => y.Equity = v),
            [FundamentalFigures.InterestExpense] = (y => y.InterestExpense, (y, v) => y.InterestExpense = v),
            [FundamentalFigures.PretaxIncome] = (y => y.PretaxIncome, (y, v) => y.PretaxIncome = v),
            [FundamentalFigures.IncomeTaxExpense] = (y => y.IncomeTaxExpense, (y, v) => y.IncomeTaxExpense = v),
        };

    public decimal? Figure(string name) => Accessors[name].Get(this);

    /// <summary>Sets a figure, rounded to the scale it is stored with, or leaves it missing when the value could not be stored.</summary>
    public void SetFigure(string name, decimal? value) =>
        Accessors[name].Set(this, value is { } v && Math.Abs(v) <= FundamentalFigures.MaxMagnitude ? Math.Round(v, FundamentalFigures.ScaleOf(name), MidpointRounding.AwayFromZero) : null);

    /// <summary>The figures of this row as stored, by name: only the ones that have a value.</summary>
    public IReadOnlyDictionary<string, decimal> Figures() =>
        FundamentalFigures.All.Select(n => (Name: n, Value: Figure(n))).Where(x => x.Value is not null).ToDictionary(x => x.Name, x => x.Value!.Value, StringComparer.Ordinal);
}
