namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The latest quote. With a display currency the amounts are converted at the latest ECB rate and <c>OriginalCurrency</c> says what the source quoted.</summary>
public sealed record QuoteDto(
    decimal Price,
    decimal? Change,
    decimal? ChangePercent,
    decimal? DayLow,
    decimal? DayHigh,
    decimal? Low52Week,
    decimal? High52Week,
    decimal? PreviousClose,
    long? Volume,
    string? Exchange,
    string Currency,
    string OriginalCurrency,
    DateTimeOffset? MarketTime,
    string Source,
    DateTimeOffset FetchedAt,
    bool MarketOpen);
