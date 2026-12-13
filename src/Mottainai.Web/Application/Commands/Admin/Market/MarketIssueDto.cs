namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary><c>Reason</c> is <c>unclassified</c> or <c>no-symbol</c>. The raw type is the catalogue's own text, so the administrator can decide.</summary>
public sealed record MarketIssueDto(string Key, string? Isin, string Name, string AssetClass, string Reason, string? RawType);
