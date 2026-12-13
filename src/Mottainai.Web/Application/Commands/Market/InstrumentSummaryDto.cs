namespace Mottainai.Web.Application.Commands.Market;

/// <summary>A card of the explorer. <c>AssetClass</c> is <c>stock|etp|crypto|index|commodity|cash|other</c>; <c>EtpKind</c> is <c>etf|etc|etn</c> for an <c>etp</c>.</summary>
public sealed record InstrumentSummaryDto(string Key, string? Isin, string Name, string? Subtitle, string AssetClass, string? EtpKind, string? Ticker, string? Country, string? LogoUrl, IReadOnlyList<string> Derivatives);
