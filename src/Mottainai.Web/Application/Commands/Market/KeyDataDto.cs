namespace Mottainai.Web.Application.Commands.Market;

public sealed record KeyDataDto(string? Sector, string? Industry, string? Country, string? Website, string? Exchange, string? Currency, string? Ticker, string? Isin, IReadOnlyList<string> Sources, DateTimeOffset? FetchedAt, string? SectorKey = null, string? IndustryKey = null, string? ClassificationOrigin = null);
