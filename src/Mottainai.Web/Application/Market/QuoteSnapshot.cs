namespace Mottainai.Web.Application.Market;

/// <summary>The latest quote of one symbol, as the source states it. Prices are <c>decimal</c>, never floating point.</summary>
public sealed record QuoteSnapshot(
    string Symbol,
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
    string? Currency,
    DateTimeOffset? MarketTime);
