namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The accounts of one fiscal year as they were known after one filing: the values, the currency, the figures' notes, and the filing that made them public. A year that is restated has several
/// versions, oldest first, and the one with the latest <c>FiledOn</c> at or before a date is the one known on that date.
/// </summary>
public sealed record OfficialYearVersion(
    int FiscalYear,
    DateOnly PeriodEnd,
    string Currency,
    IReadOnlyDictionary<string, decimal> Figures,
    bool DebtIncludesLeases,
    DateOnly FiledOn,
    string Accession,
    string Form,
    IReadOnlyDictionary<string, FigureNote> Notes,
    string DateBasis = "filed");
