namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// The asset page. <c>Blocks</c> is what the class shows (<c>chart|quote|risk|simulator|dividends|keyData|annualAccounts|about|catalogue</c>); a block in the list whose data is null says "Sin datos".
/// <c>Notices</c> are technical codes (<c>quote:rate-limited</c>, <c>history:symbol-not-found</c>…) for sources that failed this time: the page then shows what is stored, with its date.
/// <c>Risk</c> is keyed by basis (<c>TotalReturn</c>, <c>PriceOnly</c>).
/// </summary>
public sealed record InstrumentDetailDto(
    InstrumentSummaryDto Header,
    bool IsActive,
    string? Currency,
    string? BrokerUrl,
    bool CannotBeBought,
    IReadOnlyList<string> Blocks,
    QuoteDto? Quote,
    IReadOnlyDictionary<string, RiskMetricsDto> Risk,
    KeyDataDto? KeyData,
    AnnualAccountsDto? AnnualAccounts,
    DividendsDto? Dividends,
    AboutDto? About,
    CatalogueDto? Catalogue,
    IReadOnlyList<string> Notices);
