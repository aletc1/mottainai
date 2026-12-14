namespace Mottainai.Web.Application.Market;

/// <summary>
/// The latest quote of one symbol, as the source states it. Prices are <c>decimal</c>, never floating point. <c>MarketCap</c> is in the quote's (major) currency and
/// <c>FinancialCurrency</c> is the currency of the company's accounts when the source says it (INV-4: the nightly job reads both from the batched quote, 50 symbols a call).
/// </summary>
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
    DateTimeOffset? MarketTime,
    decimal? MarketCap = null,
    string? FinancialCurrency = null);
