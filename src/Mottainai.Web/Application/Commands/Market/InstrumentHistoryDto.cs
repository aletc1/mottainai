namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// The chart series. <c>Currency</c> is what the points are in; <c>OriginalCurrency</c> is what the source quotes (they differ when the page asked for a conversion, made day by day with the ECB rates).
/// <c>Notice</c> is a technical code when the series is not what was asked for (<c>fx-unavailable</c>, <c>no-intraday</c>, <c>no-history</c>). <c>Basis</c> does not apply to the 1D range.
/// </summary>
public sealed record InstrumentHistoryDto(string Range, string Basis, string? Currency, string? OriginalCurrency, IReadOnlyList<HistoryPointDto> Points, string? Source, DateTimeOffset? FetchedAt, bool MarketOpen, string? Notice);
