namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// <c>AnnualRate</c> is what the source reports; <c>TrailingTwelveMonths</c> is the sum of the events of the last 12 months. <c>Yield</c> is the annual rate over the price (a fraction).
/// <c>Distribution</c> is <c>distributing|accumulating|unknown</c>: an accumulating fund has no figures.
/// </summary>
public sealed record DividendsDto(string Distribution, decimal? AnnualRate, decimal? Yield, decimal? PayoutRatio, DateOnly? NextExDate, decimal? TrailingTwelveMonths, string? Currency, IReadOnlyList<DividendEventDto> Events, string? Source, DateTimeOffset? FetchedAt);
