namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Per official source and home region: companies with accounts stored, how many are linked to an instrument (the rest are stored, not ranked), those waiting for the IFRS map, how many have at least 4, 5 and 10 fiscal years, and per figure how many have it in their latest year.</summary>
public sealed record OfficialCoverageRowDto(string Source, string Region, int Companies, int Linked, int PendingIfrs, int FourYears, int FiveYears, int TenYears, IReadOnlyDictionary<string, int> LatestYearFigures);

/// <summary>A company with official accounts and no instrument, by size (<c>SizeBasis</c> says whether that is a public float or a revenue, never a market cap).</summary>
public sealed record UnlinkedCompanyDto(string Source, string Region, string Name, string Identifier, string? SizeBasis, decimal? SizeEur);

/// <summary>What a source has done: the SEC's bulk read and daily index, or how far the European register's index has been read (<c>IndexCursorAt</c>, the newest day a report was added).</summary>
public sealed record OfficialSourceProgressDto(string Source, DateTimeOffset? BulkReadAt, bool BulkInProgress, DateOnly? IndexThrough, DateTimeOffset? IndexCursorAt);

public sealed record FigureAgreementDto(string Figure, int Pairs, int Within);

public sealed record FigureDifferenceDto(string InstrumentKey, int FiscalYear, string Figure, decimal Relative);

/// <summary>Yahoo against the official accounts for the stocks that have both: per figure the pairs and how many are within <c>Tolerance</c> (a fraction), and the worst differences.</summary>
public sealed record SourceComparisonDto(decimal Tolerance, IReadOnlyList<FigureAgreementDto> Figures, IReadOnlyList<FigureDifferenceDto> Worst);

/// <summary>
/// One country's stocks (Europe) and how far the official accounts reach them: active stocks, how many are tied to an official company, how many have at least one and at least four official years, and how
/// many have only Yahoo's accounts. <c>NotOnRegister</c> marks the countries the register does not list today (Germany, Switzerland): their accounts stay with Yahoo until the single access point opens (ESAP, July 2027).
/// </summary>
public sealed record CountryCoverageDto(string Country, int Stocks, int Linked, int WithOfficialYears, int WithFourOfficialYears, int YahooOnly, bool NotOnRegister);

public sealed record OfficialCoverageDto(
    IReadOnlyList<OfficialCoverageRowDto> Rows,
    IReadOnlyList<UnlinkedCompanyDto> Unlinked,
    IReadOnlyList<OfficialSourceProgressDto> Progress,
    SourceComparisonDto Comparison,
    IReadOnlyList<CountryCoverageDto> Countries);
