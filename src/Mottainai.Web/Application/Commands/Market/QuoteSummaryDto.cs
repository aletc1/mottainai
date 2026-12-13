namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The stored quote of an instrument, in the currency the source quoted, with its source and the time it was fetched. <c>ChangePercent</c> is in percent, as the source gives it.</summary>
public sealed record QuoteSummaryDto(decimal Price, decimal? ChangePercent, string Currency, string Source, DateTimeOffset FetchedAt, DateTimeOffset? MarketTime);
