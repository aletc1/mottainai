using Mottainai.Web.Application.Commands.Investment;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// A card of the explorer. <c>AssetClass</c> is <c>stock|etp|crypto|index|commodity|cash|other</c>; <c>EtpKind</c> is <c>etf|etc|etn</c> for an <c>etp</c>.
/// <c>LastQuote</c> and <c>Analysis</c> are only filled by the search (INV-2): the stored quote as it is, never a fetch, and the mark of the family's analysis.
/// <c>Checks</c> (INV-7, stocks only, the search only) are the counts of the stock's warning checks. <c>Screen</c> (INV-7b, stocks, the search only) is how many of the nine criteria of the initial screen are met. <c>Focus</c> (INV-8, stocks, the search only) is its place in this week's global list, when it is in it. <c>SectorKey</c> and <c>IndustryKey</c> (INV-4) are keys of the taxonomy, not names: the page translates them.
/// </summary>
public sealed record InstrumentSummaryDto(
    string Key,
    string? Isin,
    string Name,
    string? Subtitle,
    string AssetClass,
    string? EtpKind,
    string? Ticker,
    string? Country,
    string? LogoUrl,
    IReadOnlyList<string> Derivatives,
    QuoteSummaryDto? LastQuote = null,
    AnalysisMarkDto? Analysis = null,
    string? SectorKey = null,
    string? IndustryKey = null,
    Checks.CheckSummaryDto? Checks = null,
    FocusMarkDto? Focus = null,
    Checks.ScreenCountsDto? Screen = null);
