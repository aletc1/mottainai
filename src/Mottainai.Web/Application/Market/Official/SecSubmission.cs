namespace Mottainai.Web.Application.Market.Official;

/// <summary>A company's own record at the SEC: name, industry code, entity type, tickers and exchanges, and its most recent filings (newest first).</summary>
public sealed record SecSubmission(string Cik, string? Name, string? Sic, string? EntityType, IReadOnlyList<string> Tickers, IReadOnlyList<string> Exchanges, IReadOnlyList<SecFilingRef> Filings);
